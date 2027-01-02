using EarTrumpet.DataModel;
using EarTrumpet.Logic;
using EarTrumpet.UI.Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace EarTrumpet.UI.ViewModels
{
    public class FullWindowViewModel : BindableBase, IPopupHostViewModel
    {
        public static readonly int SmallDeviceCountLimit = WindowSizePolicy.SmallDeviceCountLimit;

        // The devices this window shows. Owned by the window: the shared VisibleDevices
        // collection is never modified here.
        public ObservableCollection<DeviceViewModel> Devices { get; } = new ObservableCollection<DeviceViewModel>();
        public ModalDialogViewModel Dialog { get; }
        public ICommand DisplaySettingsChanged { get; }
        public bool IsManyDevicesMode => Devices.Count > SmallDeviceCountLimit;

        public bool ShowDefaultDeviceOnly
        {
            get => _settings.MixerShowDefaultDeviceOnly;
            set => _settings.MixerShowDefaultDeviceOnly = value;
        }

        private readonly DeviceCollectionViewModel _mainViewModel;
        private readonly AppSettings _settings;
        private WindowViewState _state;

        public FullWindowViewModel(DeviceCollectionViewModel mainViewModel, AppSettings settings)
        {
            Dialog = new ModalDialogViewModel();
            _mainViewModel = mainViewModel;
            _settings = settings;
            _mainViewModel.OnFullWindowOpened();

            Devices.CollectionChanged += (_, __) => RaisePropertyChanged(nameof(IsManyDevicesMode));
            _mainViewModel.AllDevices.CollectionChanged += OnSourceDevicesChanged;
            _mainViewModel.VisibleDevices.CollectionChanged += OnSourceDevicesChanged;
            _mainViewModel.DefaultChanged += OnDefaultDeviceChanged;
            _settings.MixerShowDefaultDeviceOnlyChanged += OnShowDefaultDeviceOnlyChanged;
            SyncDevices();

            DisplaySettingsChanged = new RelayCommand(() => Dialog.IsVisible = false);
        }

        // The view model lives as long as its window, but the collections and events it
        // listens to live as long as the app: the window calls this when it closes.
        public void Detach()
        {
            _mainViewModel.AllDevices.CollectionChanged -= OnSourceDevicesChanged;
            _mainViewModel.VisibleDevices.CollectionChanged -= OnSourceDevicesChanged;
            _mainViewModel.DefaultChanged -= OnDefaultDeviceChanged;
            _settings.MixerShowDefaultDeviceOnlyChanged -= OnShowDefaultDeviceOnlyChanged;
        }

        private void OnSourceDevicesChanged(object sender, NotifyCollectionChangedEventArgs e) => SyncDevices();

        private void OnDefaultDeviceChanged(object sender, DeviceViewModel e) => SyncDevices();

        private void OnShowDefaultDeviceOnlyChanged()
        {
            RaisePropertyChanged(nameof(ShowDefaultDeviceOnly));
            SyncDevices();
        }

        private List<DeviceViewModel> GetWantedDevices()
        {
            if (!_settings.MixerShowDefaultDeviceOnly)
            {
                return _mainViewModel.VisibleDevices.ToList();
            }

            // Resolve the default by id among the live devices: a device that disconnects and
            // comes back is a new object with the same id, and Default can briefly point at
            // the removed one. A hidden default still shows: it is the one the user asked for.
            var defaultId = _mainViewModel.Default?.Id;
            var device = defaultId == null ? null : _mainViewModel.AllDevices.FirstOrDefault(d => d.Id == defaultId);
            return device == null ? new List<DeviceViewModel>() : new List<DeviceViewModel> { device };
        }

        // Brings Devices to the wanted list with the fewest changes, so device views that
        // stay are not rebuilt.
        private void SyncDevices()
        {
            var wanted = GetWantedDevices();

            var removedAny = false;
            for (var i = Devices.Count - 1; i >= 0; i--)
            {
                if (!wanted.Contains(Devices[i]))
                {
                    Devices.RemoveAt(i);
                    removedAny = true;
                }
            }

            for (var i = 0; i < wanted.Count; i++)
            {
                var index = Devices.IndexOf(wanted[i]);
                if (index < 0)
                {
                    Devices.Insert(i, wanted[i]);
                }
                else if (index != i)
                {
                    Devices.Move(index, i);
                }
            }

            if (removedAny)
            {
                // The popup may belong to a device that is no longer shown.
                Dialog.IsVisible = false;
            }
        }

        public void OpenPopup(object vm, FrameworkElement container)
        {
            Dialog.IsVisible = false;

            if (vm is IAppItemViewModel)
            {
                Dialog.Focused = new FocusedAppItemViewModel(_mainViewModel, (IAppItemViewModel)vm);
            }
            else
            {
                var deviceViewModel = new FocusedDeviceViewModel(_mainViewModel, (DeviceViewModel)vm);
                if (deviceViewModel.IsApplicable)
                {
                    Dialog.Focused = deviceViewModel;
                }
            }

            if (Dialog.Focused != null)
            {
                Dialog.Focused.RequestClose += () => Dialog.IsVisible = false;
                Dialog.Source = container;
                Dialog.IsVisible = true;
            }
        }

        public void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            switch (_state)
            {
                case WindowViewState.Open:
                    _state = WindowViewState.Closing;
                    e.Cancel = true;

                    Dialog.IsVisible = false;
                    _mainViewModel.OnFullWindowClosed();

                    var window = (Window)sender;
                    WindowAnimationLibrary.BeginWindowExitAnimation(window, () =>
                    {
                        _state = WindowViewState.CloseReady;
                        window.Close();
                    });
                    break;
                case WindowViewState.Closing:
                    // Ignore any requests while playing the close animation.
                    e.Cancel = true;
                    break;
                case WindowViewState.CloseReady:
                    // Accept the close.
                    break;
            }
        }

        public void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                if (Dialog.IsVisible)
                {
                    Dialog.IsVisible = false;
                }
                else
                {
                    ((Window)sender).Close();
                }
            }
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.Z)
            {
                ApplyUndo();
                e.Handled = true;
            }
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.Y)
            {
                ApplyRedo();
                e.Handled = true;
            }
            else if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.P)
            {
                CommandPaletteHelper.Show();
                e.Handled = true;
            }
        }

        private void ApplyUndo()
        {
            var action = App.UndoService.Undo();
            if (action != null) UndoRedoHelper.ApplyAction(action, isUndo: true);
        }

        private void ApplyRedo()
        {
            var action = App.UndoService.Redo();
            if (action != null) UndoRedoHelper.ApplyAction(action, isUndo: false);
        }

        public void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            Dialog.IsVisible = false;
        }

        public void OnLocationChanged(object sender, EventArgs e)
        {
            Dialog.IsVisible = false;
        }

        public void OnLightDismissBorderPreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            Dialog.IsVisible = false;
            e.Handled = true;
        }
    }
}
