using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ScadaHmiWaterTank.Controls;
using ScadaHmiWaterTank.ViewModels;
using ScadaHmiWaterTank.Views;

namespace ScadaHmiWaterTank
{
    public partial class MainWindow : Window
    {
        private const double CompactHeaderWidth = 1040;
        private const double CompactFooterWidth = 1140;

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

        private void HeaderGrid_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            var isCompact = e.NewSize.Width < CompactHeaderWidth;
            Grid.SetColumnSpan(HeaderTitleBlock, isCompact ? 2 : 1);
            Grid.SetRow(HeaderControlsPanel, isCompact ? 1 : 0);
            Grid.SetColumn(HeaderControlsPanel, isCompact ? 0 : 1);
            Grid.SetColumnSpan(HeaderControlsPanel, isCompact ? 2 : 1);
            HeaderControlsPanel.HorizontalAlignment = isCompact ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            HeaderControlsPanel.Margin = isCompact ? new Thickness(0, 8, 0, 0) : new Thickness(0);
        }

        private void FooterGrid_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            var isCompact = e.NewSize.Width < CompactFooterWidth;
            Grid.SetRow(FooterPlcNotePanel, isCompact ? 1 : 0);
            Grid.SetColumn(FooterPlcNotePanel, isCompact ? 0 : 2);
            Grid.SetColumnSpan(FooterPlcNotePanel, isCompact ? 3 : 1);
            FooterPlcNotePanel.HorizontalAlignment = isCompact ? HorizontalAlignment.Center : HorizontalAlignment.Right;
            FooterPlcNotePanel.Margin = isCompact ? new Thickness(0, 2, 0, 0) : new Thickness(12, 0, 0, 0);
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
            var source = e.OriginalSource as DependencyObject;
            if (!BentoDragDropHelper.IsWithinDragHandle(source))
            {
                _draggedTile = null;
                return;
            }

            _draggedTile = BentoDragDropHelper.FindTile(source);
            _dragStart = e.GetPosition(this);
        }

        private void Tiles_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            _draggedTile = null;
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
                var data = BentoDragDropHelper.CreateDragData(tile);
                DragDrop.DoDragDrop(BentoItemsControl, data, DragDropEffects.Move);
            }
            finally
            {
                _viewModel.ClearDragTargets();
            }
        }

        private void Tiles_DragOver(object sender, DragEventArgs e)
        {
            var source = BentoDragDropHelper.TryGetDraggedTile(e.Data);
            if (source is null)
            {
                e.Effects = DragDropEffects.None;
                e.Handled = true;
                return;
            }

            var target = BentoDragDropHelper.FindTile(e.OriginalSource as DependencyObject);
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
                var source = BentoDragDropHelper.TryGetDraggedTile(e.Data);
                if (source is null)
                {
                    return;
                }

                var target = BentoDragDropHelper.FindTile(e.OriginalSource as DependencyObject);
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
    }
}
