using EarTrumpet.DataModel;
using EarTrumpet.Extensions;
using EarTrumpet.Interop;
using EarTrumpet.Interop.MMDeviceAPI;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace EarTrumpet.Diagnosis
{
    /// <summary>
    /// Read-only walk of each playback endpoint's adapter topology, in the order the
    /// classic Sound panel's Levels tab reads it (GitHub #95). Lists part names,
    /// kinds and their current volume/mute so a report shows which hardware
    /// monitoring controls (Line In, S/PDIF In, Mic) a driver exposes.
    /// </summary>
    internal static class PlaybackTopologyDump
    {
        private const int MaxDepth = 24;
        private const int MaxPartsPerDevice = 300;

        private static readonly Guid IID_IAudioVolumeLevel = typeof(IAudioVolumeLevel).GUID;
        private static readonly Guid IID_IAudioMute = typeof(IAudioMute).GUID;

        private static readonly Dictionary<Guid, string> KnownSubtypes = new Dictionary<Guid, string>
        {
            [Guid.Empty] = "none",
            [new Guid("3A5ACC00-C557-11D0-8A2B-00A0C9255AC1")] = "volume",
            [new Guid("02B223C0-C557-11D0-8A2B-00A0C9255AC1")] = "mute",
            [new Guid("DA441A60-C556-11D0-8A2B-00A0C9255AC1")] = "sum",
            [new Guid("2CEAF780-C556-11D0-8A2B-00A0C9255AC1")] = "mux",
            [new Guid("507AE360-C554-11D0-8A2B-00A0C9255AC1")] = "dac",
            [new Guid("4D837FE0-C555-11D0-8A2B-00A0C9255AC1")] = "adc",
            [new Guid("6994AD04-93EF-11D0-A3CC-00A0C9223196")] = "audio bridge",
            [new Guid("DFF21CE1-F70F-11D0-B917-00A0C9223196")] = "speaker",
            [new Guid("DFF21CE2-F70F-11D0-B917-00A0C9223196")] = "headphones",
            [new Guid("DFF21BE1-F70F-11D0-B917-00A0C9223196")] = "microphone",
            [new Guid("DFF21FE1-F70F-11D0-B917-00A0C9223196")] = "analog connector",
            [new Guid("DFF21FE2-F70F-11D0-B917-00A0C9223196")] = "digital audio interface",
            [new Guid("DFF21FE3-F70F-11D0-B917-00A0C9223196")] = "line connector",
            [new Guid("DFF21FE5-F70F-11D0-B917-00A0C9223196")] = "s/pdif interface",
            [new Guid("E2E6BC86-3765-4A22-A2C0-6D5F9CF1B3F2")] = "hdmi interface",
            [new Guid("D1B9CC2A-F519-417F-91C9-55FA65481001")] = "displayport interface",
            [new Guid("DFF220E3-F70F-11D0-B917-00A0C9223196")] = "cd player",
        };

        public static void Append(StringBuilder builder)
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            var devices = enumerator.EnumAudioEndpoints(EDataFlow.eRender, DeviceState.ACTIVE | DeviceState.UNPLUGGED);
            var count = devices.GetCount();
            for (uint i = 0; i < count; i++)
            {
                try
                {
                    AppendDevice(builder, devices.Item(i));
                }
                catch (Exception ex)
                {
                    builder.AppendLine($"  device {i} failed: {Describe(ex)}");
                }
            }
        }

        private static void AppendDevice(StringBuilder builder, IMMDevice device)
        {
            var state = device.GetState() == DeviceState.ACTIVE ? "active" : "unplugged";
            builder.AppendLine($"{AudioEndpointHelper.ReadName(device)} ({state}) Id: {device.GetId()}");

            var topology = device.Activate<IDeviceTopology>();
            var connectorCount = topology.GetConnectorCount();
            for (uint c = 0; c < connectorCount; c++)
            {
                var connector = topology.GetConnector(c);
                if (!connector.IsConnected())
                {
                    builder.AppendLine("  (endpoint connector not connected)");
                    continue;
                }

                var budget = new WalkBudget();
                Walk(builder, (IPart)connector.GetConnectedTo(), 1, budget, isStart: true);
                if (budget.Parts >= MaxPartsPerDevice)
                {
                    builder.AppendLine($"  (stopped after {MaxPartsPerDevice} parts)");
                }
            }
        }

        private sealed class WalkBudget
        {
            public readonly HashSet<string> Seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public int Parts;
        }

        private static void Walk(StringBuilder builder, IPart part, int depth, WalkBudget budget, bool isStart)
        {
            var indent = new string(' ', depth * 2);
            if (depth > MaxDepth || budget.Parts >= MaxPartsPerDevice)
            {
                return;
            }

            try
            {
                if (!budget.Seen.Add(part.GetGlobalId()))
                {
                    return;
                }
                budget.Parts++;

                var type = part.GetPartType();
                builder.AppendLine(indent + DescribePart(part, type));

                // A connector that isn't where we entered leads into another filter
                // (topology <-> wave). Follow it once and keep walking on that side.
                if (!isStart && type == PartType.Connector && part is IConnector connector && connector.IsConnected())
                {
                    var across = (IPart)connector.GetConnectedTo();
                    if (budget.Seen.Add(across.GetGlobalId()))
                    {
                        builder.AppendLine(indent + "  continues in another filter:");
                        budget.Parts++;
                        builder.AppendLine(indent + "  " + DescribePart(across, across.GetPartType()));
                        WalkIncoming(builder, across, depth + 1, budget);
                    }
                    return;
                }

                WalkIncoming(builder, part, depth, budget);
            }
            catch (Exception ex)
            {
                builder.AppendLine($"{indent}part failed: {Describe(ex)}");
            }
        }

        private static void WalkIncoming(StringBuilder builder, IPart part, int depth, WalkBudget budget)
        {
            IPartsList incoming;
            try
            {
                incoming = part.EnumPartsIncoming();
            }
            catch (Exception ex) when (ex.Is(HRESULT.ERROR_NOT_FOUND))
            {
                return; // No incoming parts: a source pin.
            }

            var count = incoming.GetCount();
            for (uint i = 0; i < count; i++)
            {
                Walk(builder, incoming.GetPart(i), depth + 1, budget, isStart: false);
            }
        }

        private static string DescribePart(IPart part, PartType type)
        {
            var name = part.GetName();
            var subtype = part.GetSubType();
            var line = new StringBuilder();
            line.Append(type == PartType.Connector ? "connector " : "subunit ");
            line.Append(string.IsNullOrEmpty(name) ? "(unnamed)" : $"\"{name}\"");
            line.Append(" [").Append(KnownSubtypes.TryGetValue(subtype, out var known) ? known : subtype.ToString("B")).Append(']');

            var controls = Enumerable.Range(0, (int)part.GetControlInterfaceCount())
                .Select(i => part.GetControlInterface((uint)i).GetIID())
                .ToArray();
            if (controls.Contains(IID_IAudioVolumeLevel))
            {
                line.Append(" volume ").Append(DescribeVolume((IAudioVolumeLevel)Activate(part, IID_IAudioVolumeLevel)));
            }
            if (controls.Contains(IID_IAudioMute))
            {
                line.Append(((IAudioMute)Activate(part, IID_IAudioMute)).GetMute() ? " muted" : " unmuted");
            }
            return line.ToString();
        }

        private static string DescribeVolume(IAudioVolumeLevel volume)
        {
            var channels = volume.GetChannelCount();
            if (channels == 0)
            {
                return "(no channels)";
            }

            volume.GetLevelRange(0, out var min, out var max, out var step);
            var levels = Enumerable.Range(0, (int)channels).Select(c => Db(volume.GetLevel((uint)c)));
            return $"{string.Join("/", levels)} dB (range {Db(min)}..{Db(max)}, step {step.ToString("0.###", CultureInfo.InvariantCulture)})";
        }

        private static object Activate(IPart part, Guid iid)
        {
            part.Activate((uint)CLSCTX.CLSCTX_INPROC_SERVER, ref iid, out var control);
            return control;
        }

        private static string Db(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);

        private static string Describe(Exception ex) => $"0x{ex.HResult:X8} {ex.Message}";
    }
}
