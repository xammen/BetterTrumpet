using EarTrumpet.Interop.Helpers;
using System;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace EarTrumpet.UI.Views
{
    public partial class ChangelogWindow : Window
    {
        private const string ChangelogUrl = "https://bettertrumpet.com/changelog";
        private const string ButterSmoothUrl = "https://buttersmooth.app";
        private const string LetterUrl = "https://hiii.boo/letter";

        // Assets/buttersmooth-turn.jpg: one turn of the block, left to right, top to bottom.
        private const int TurnColumns = 10;
        private const int TurnRows = 6;
        private const int TurnFrames = 59;
        private static readonly TimeSpan TurnFrameDuration = TimeSpan.FromMilliseconds(40);

        public ChangelogWindow(bool showButterSmooth)
        {
            InitializeComponent();

            VersionMessage.Text = string.Format(
                CultureInfo.CurrentCulture,
                EarTrumpet.Properties.Resources.ChangelogSubtitle,
                App.PackageVersion);

            // After an update the installer starts us in the background, where this would open behind
            // the window in use and never be seen. Stay on top until the first click or Close.
            Topmost = true;
            PreviewMouseDown += (_, __) => Topmost = false;
            ContentRendered += (_, __) => Trace.WriteLine($"ChangelogWindow: Shown, ButterSmooth={showButterSmooth}");

            if (!showButterSmooth)
            {
                ButterSmoothCard.Visibility = Visibility.Collapsed;
            }
            else if (SystemParameters.ClientAreaAnimation)
            {
                ContentRendered += (_, __) => TurnButterOnce();
            }
        }

        // ButterSmooth runs on 64-bit Intel/AMD Windows 11 only.
        public static bool CanRunButterSmooth() =>
            Environment.OSVersion.Version.Build >= 22000 && RuntimeInformation.OSArchitecture == Architecture.X64;

        private void TurnButterOnce()
        {
            var sheet = new ImageBrush(new BitmapImage(new Uri("pack://application:,,,/BetterTrumpet;component/Assets/buttersmooth-turn.jpg")))
            {
                Viewbox = GetTurnFrame(0),
            };
            ButterTurn.Fill = sheet;
            ButterTurn.Visibility = Visibility.Visible;

            var turn = new RectAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(350) };
            for (var i = 0; i < TurnFrames; i++)
            {
                turn.KeyFrames.Add(new DiscreteRectKeyFrame(GetTurnFrame(i), TurnFrameDuration * i));
            }
            // The sheet is about 37 MB once decoded: back to the still picture when the turn ends.
            turn.Completed += (_, __) =>
            {
                ButterTurn.Visibility = Visibility.Collapsed;
                ButterTurn.Fill = null;
            };
            sheet.BeginAnimation(TileBrush.ViewboxProperty, turn);
        }

        private static Rect GetTurnFrame(int index) => new Rect(
            (index % TurnColumns) / (double)TurnColumns,
            (index / TurnColumns) / (double)TurnRows,
            1.0 / TurnColumns,
            1.0 / TurnRows);

        private void OpenButterSmooth_Click(object sender, RoutedEventArgs e) => ProcessHelper.OpenWebLinkNoThrow(ButterSmoothUrl);

        private void ReadLetter_Click(object sender, RoutedEventArgs e) => ProcessHelper.OpenWebLinkNoThrow(LetterUrl);

        private void ViewReleaseNotes_Click(object sender, RoutedEventArgs e) => ProcessHelper.OpenWebLinkNoThrow(ChangelogUrl);

        private void Continue_Click(object sender, RoutedEventArgs e) => Close();

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                DragMove();
            }
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Close();
            }
        }
    }
}
