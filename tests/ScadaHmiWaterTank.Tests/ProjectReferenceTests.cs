using System.Collections;
using System.IO;
using System.Resources;
using System.Windows.Media.Imaging;

namespace ScadaHmiWaterTank.Tests;

public sealed class ProjectReferenceTests
{
    [Fact]
    public void ProductionAssemblyIsReferenced()
    {
        Assert.Equal("ScadaHmiWaterTank", typeof(global::ScadaHmiWaterTank.App).Assembly.GetName().Name);
    }

    [Fact]
    public void ApplicationIconResource_IsEmbeddedAndDecodable()
    {
        var assembly = typeof(global::ScadaHmiWaterTank.App).Assembly;
        using var resourceStream = assembly.GetManifestResourceStream("ScadaHmiWaterTank.g.resources");
        Assert.NotNull(resourceStream);

        using var reader = new ResourceReader(resourceStream);
        Stream? iconStream = null;
        foreach (DictionaryEntry entry in reader)
        {
            if (string.Equals(entry.Key as string, "assets/app-icon.ico", StringComparison.OrdinalIgnoreCase))
            {
                iconStream = entry.Value as Stream;
                break;
            }
        }

        Assert.NotNull(iconStream);
        var decoder = new IconBitmapDecoder(
            iconStream,
            BitmapCreateOptions.PreservePixelFormat,
            BitmapCacheOption.OnLoad);
        Assert.NotEmpty(decoder.Frames);
        Assert.True(decoder.Frames[0].PixelWidth > 0);
    }
}
