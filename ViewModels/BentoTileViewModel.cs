using CommunityToolkit.Mvvm.ComponentModel;

namespace ScadaHmiWaterTank.ViewModels
{
    /// <summary>
    /// Base item rendered by the Bento dashboard. Instances are ordered by the persisted layout.
    /// </summary>
    public abstract partial class BentoTileViewModel : ObservableObject
    {
        protected BentoTileViewModel(string id, string title, int span, string iconGlyph = "\uE8A1")
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("Tile ID is required.", nameof(id));
            }

            if (span is < 1 or > 2)
            {
                throw new ArgumentOutOfRangeException(nameof(span), "Tile span must be 1 or 2.");
            }

            Id = id;
            Title = title;
            Span = span;
            IconGlyph = iconGlyph;
        }

        public string Id { get; }

        public string Title { get; }

        public int Span { get; }

        public string IconGlyph { get; }

        [ObservableProperty]
        private bool _isDragTarget;
    }
}
