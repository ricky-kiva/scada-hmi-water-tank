using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ScadaHmiWaterTank.ViewModels;
using ScadaHmiWaterTank.Views;

namespace ScadaHmiWaterTank
{
    public partial class MainWindow : Window
    {
        private readonly MainViewModel _viewModel;
        private readonly Func<SettingsViewModel> _settingsFactory;
        private Point _dragStart;
        private BentoTileViewModel? _draggedTile;

        public MainWindow(MainViewModel viewModel, Func<SettingsViewModel> settingsFactory)
        {
            ArgumentNullException.ThrowIfNull(viewModel);
            ArgumentNullException.ThrowIfNull(settingsFactory);

            InitializeComponent();

            _viewModel = viewModel;
            _settingsFactory = settingsFactory;
            DataContext = viewModel;

            viewModel.SettingsRequested += OnSettingsRequested;
            Loaded += OnLoaded;
            Closed += OnClosed;
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            try
            {
                await _viewModel.InitializeAsync();
            }
            catch (Exception exception)
            {
                _viewModel.HasStatusAlert = true;
                _viewModel.StatusText = $"Startup failed: {exception.Message}";
            }
        }

        private void OnClosed(object? sender, EventArgs e)
        {
            _viewModel.SettingsRequested -= OnSettingsRequested;
            Loaded -= OnLoaded;
            Closed -= OnClosed;
        }

        private async void OnSettingsRequested(object? sender, EventArgs e)
        {
            try
            {
                var settingsViewModel = _settingsFactory();
                var dialog = new SettingsDialog(settingsViewModel) { Owner = this };

                if (dialog.ShowDialog() == true)
                {
                    await _viewModel.ApplySettingsAsync();
                }
            }
            catch (Exception exception)
            {
                _viewModel.HasStatusAlert = true;
                _viewModel.StatusText = $"Settings failed: {exception.Message}";
            }
        }

        private void TileCard_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (Keyboard.Modifiers != ModifierKeys.Alt
                || sender is not FrameworkElement { DataContext: BentoTileViewModel tile })
            {
                return;
            }

            if (e.SystemKey == Key.Left || e.Key == Key.Left)
            {
                _viewModel.MoveTileByOffset(tile.Id, -1);
                e.Handled = true;
            }
            else if (e.SystemKey == Key.Right || e.Key == Key.Right)
            {
                _viewModel.MoveTileByOffset(tile.Id, 1);
                e.Handled = true;
            }
        }

        private void Tiles_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!IsWithinDragHandle(e.OriginalSource as DependencyObject))
            {
                return;
            }

            _draggedTile = FindTile(e.OriginalSource as DependencyObject);
            _dragStart = e.GetPosition(this);
        }

        private void Tiles_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || _draggedTile is null)
            {
                return;
            }

            var position = e.GetPosition(this);
            if (Math.Abs(position.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance
                && Math.Abs(position.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
            {
                return;
            }

            var tile = _draggedTile;
            _draggedTile = null;
            try
            {
                DragDrop.DoDragDrop(this, tile, DragDropEffects.Move);
            }
            finally
            {
                _viewModel.ClearDragTargets();
            }
        }

        private void Tiles_DragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetData(typeof(BentoTileViewModel)) is not BentoTileViewModel source)
            {
                e.Effects = DragDropEffects.None;
                e.Handled = true;
                return;
            }

            var target = FindTile(e.OriginalSource as DependencyObject);
            foreach (var tile in _viewModel.Tiles)
            {
                tile.IsDragTarget = target is not null
                    && ReferenceEquals(tile, target)
                    && !string.Equals(source.Id, target.Id, StringComparison.Ordinal);
            }

            e.Effects = target is not null && !string.Equals(source.Id, target.Id, StringComparison.Ordinal)
                ? DragDropEffects.Move
                : DragDropEffects.None;
            e.Handled = true;
        }

        private void Tiles_DragLeave(object sender, DragEventArgs e)
        {
            if (e.OriginalSource is FrameworkElement element && ReferenceEquals(element, BentoItemsControl))
            {
                _viewModel.ClearDragTargets();
            }
        }

        private void Tiles_Drop(object sender, DragEventArgs e)
        {
            try
            {
                if (e.Data.GetData(typeof(BentoTileViewModel)) is not BentoTileViewModel source)
                {
                    return;
                }

                var target = FindTile(e.OriginalSource as DependencyObject);
                if (target is not null && !string.Equals(source.Id, target.Id, StringComparison.Ordinal))
                {
                    _viewModel.MoveTile(source.Id, target.Id);
                }
            }
            finally
            {
                _viewModel.ClearDragTargets();
            }
        }

        private static BentoTileViewModel? FindTile(DependencyObject? source)
        {
            while (source is not null)
            {
                if (source is FrameworkElement { DataContext: BentoTileViewModel tile })
                {
                    return tile;
                }

                source = VisualTreeHelper.GetParent(source);
            }

            return null;
        }

        private static bool IsWithinDragHandle(DependencyObject? source)
        {
            while (source is not null)
            {
                if (source is FrameworkElement { Tag: "DragHandle" })
                {
                    return true;
                }

                source = VisualTreeHelper.GetParent(source);
            }

            return false;
        }
    }
}
