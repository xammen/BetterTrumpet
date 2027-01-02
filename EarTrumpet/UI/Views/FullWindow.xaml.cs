using EarTrumpet.Extensions;
using EarTrumpet.Interop;
using EarTrumpet.Logic;
using EarTrumpet.UI.ViewModels;
using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;

namespace EarTrumpet.UI.Views
{
    public partial class FullWindow : Window
    {
        private readonly double _windowAndItemSize;
        private bool _restoredUserSize;
        private bool _wasManyDevicesMode;
        private FullWindowViewModel ViewModel => (FullWindowViewModel)DataContext;

        public FullWindow()
        {
            Trace.WriteLine("FullWindow .ctor");
            Closed += (_, __) =>
            {
                Trace.WriteLine("FullWindow Closed");
                ViewModel.Devices.CollectionChanged -= OnDevicesChanged;
                ViewModel.Detach();
            };

            _windowAndItemSize = (double)App.Current.Resources["WindowAndItemSize"];

            InitializeComponent();
            SourceInitialized += (sender, __) =>
            {
                this.Cloak();
                this.EnableRoundedCornersIfApplicable();

                if (App.Settings.FullMixerWindowPlacement != null)
                {
                    User32.SetWindowPlacement(new WindowInteropHelper((Window)sender).Handle, App.Settings.FullMixerWindowPlacement.Value);
                }
            };

            Closing += (sender, __) =>
            {
                if (User32.GetWindowPlacement(new WindowInteropHelper((Window)sender).Handle, out var placement))
                {
                    App.Settings.FullMixerWindowPlacement = placement;
                }

                // Only a many-devices size is the user's: with few devices (or only the
                // default device shown) the window sizes itself, and the saved size is kept.
                if (WindowSizePolicy.ShouldRestoreUserSize(ViewModel.Devices.Count))
                {
                    SaveUserSize();
                }
            };

            // Auto-size on the first layout pass.
            SizeToContent = SizeToContent.WidthAndHeight;
            MaxWidth = FullWindowViewModel.SmallDeviceCountLimit * _windowAndItemSize;
            ContentRendered += (_, __) =>
            {
                // Update the size as devices change:
                ViewModel.Devices.CollectionChanged += OnDevicesChanged;
                OnDevicesChanged(null, null);
            };
        }

        private void SaveUserSize()
        {
            if (WindowSizePolicy.TryNormalize(ActualWidth, ActualHeight, out var width, out var height))
            {
                App.Settings.MixerWindowWidth = width;
                App.Settings.MixerWindowHeight = height;
            }
        }

        private void OnDevicesChanged(object sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            if (_wasManyDevicesMode && !ViewModel.IsManyDevicesMode)
            {
                // Leaving the resizable layout (a device left, or "show only the default
                // device" was turned on): keep the user's size for when it comes back.
                SaveUserSize();
            }
            _wasManyDevicesMode = ViewModel.IsManyDevicesMode;

            if (ViewModel.Devices.Count == FullWindowViewModel.SmallDeviceCountLimit + 1 && e != null && e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Add)
            {
                // We're growing from auto-size to fixed-size, we need to make space for the padding at the bottom.
                MaxWidth = FullWindowViewModel.SmallDeviceCountLimit * _windowAndItemSize;
                UpdateLayout();
            }

            if (ViewModel.Devices.Count == 0)
            {
                // No devices panel with auto layout.
                MaxWidth = double.PositiveInfinity;
                MinHeight = 0;
            }
            else
            {
                // Pick a value so the user can't make the window too small by accident.
                MinHeight = 200;
                // Don't let the user expand past the last device.
                MaxWidth = 2 /* Window borders */ + 
                    ViewModel.Devices.Count * _windowAndItemSize;
            }

            SizeToContent = ViewModel.IsManyDevicesMode ? SizeToContent.Manual : SizeToContent.WidthAndHeight;
            ResizeMode = ViewModel.IsManyDevicesMode ? ResizeMode.CanResize : ResizeMode.NoResize;
            this.RemoveWindowStyle(User32.WS_MAXIMIZEBOX);

            if (WindowSizePolicy.ShouldRestoreUserSize(ViewModel.Devices.Count))
            {
                if (!_restoredUserSize &&
                    WindowSizePolicy.TryNormalize(App.Settings.MixerWindowWidth, App.Settings.MixerWindowHeight, out var width, out var height))
                {
                    Width = width;
                    Height = height;
                    _restoredUserSize = true;
                }
            }
            else
            {
                _restoredUserSize = false;
            }
        }
    }
}
