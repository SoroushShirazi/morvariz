// Batch86: connector config + capability unit tests (no database).
// Secret-looking keys are rejected structurally; capabilities are explicit.

using DentalLab.Application.Integration;
using DentalLab.Application.Integration.Connectors;

namespace DentalLab.UnitTests;

public sealed class IntegrationConnectorTests
{
    [Fact]
    public void Capabilities_Are_Explicit_And_Known()
    {
        Assert.Equal(
            new HashSet<string> { "package.export", "import.validate", "status.query", "connection.test" },
            IntegrationCapabilities.All);
        var file = new FileBasedConnector();
        Assert.False(file.Simulated);
        Assert.Equal("FileBased", file.Kind);
        var sim = new TestAdapterConnector();
        Assert.True(sim.Simulated);
        Assert.True(IntegrationConnectors.Supports(file, Domain.Integration.IntegrationJobOperation.ExportPackage));
        Assert.False(IntegrationConnectors.Supports(file, (Domain.Integration.IntegrationJobOperation)999));
        Assert.True(IntegrationConnectors.Resolve("FileBased").IsSuccess);
        Assert.True(IntegrationConnectors.Resolve("TestAdapter").IsSuccess);
        Assert.Equal("validation", IntegrationConnectors.Resolve("LaserBeam").Error!.Code);
    }

    [Fact]
    public void Config_Validator_Accepts_Whitelisted_Keys()
    {
        Assert.True(IntegrationConfigValidator.Validate(null).IsSuccess);
        Assert.True(IntegrationConfigValidator.Validate("").IsSuccess);
        Assert.True(IntegrationConfigValidator.Validate("""{"label":"cell-a","notes":"x"}""").IsSuccess);
    }

    [Theory]
    [InlineData("""{"apiKey":"abc"}""")]
    [InlineData("""{"password":"x"}""")]
    [InlineData("""{"secret":"x"}""")]
    [InlineData("""{"token":"x"}""")]
    [InlineData("""{"privateKey":"x"}""")]
    [InlineData("""{"credential":"x"}""")]
    public void Config_Validator_Rejects_Secret_Looking_Keys(string json)
    {
        var result = IntegrationConfigValidator.Validate(json);
        Assert.True(result.IsFailure);
        Assert.Equal("validation", result.Error!.Code);
        Assert.Contains("credential", result.Error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("not-json")]
    [InlineData("[1,2]")]
    [InlineData("""{"unknownKey":"x"}""")]
    [InlineData("""{"label":""}""")]
    [InlineData("""{"label":42}""")]
    public void Config_Validator_Rejects_Bad_Shapes(string json)
    {
        Assert.Equal("validation", IntegrationConfigValidator.Validate(json).Error!.Code);
    }

    [Fact]
    public void Exchange_Formats_Matrix_Is_Honest()
    {
        Assert.True(ExchangeFormats.IsStudioParsable("arch.stl"));
        Assert.True(ExchangeFormats.IsStudioParsable("arch.OBJ"));
        Assert.False(ExchangeFormats.IsStudioParsable("sheet.pdf"));
        Assert.Null(ExchangeFormats.ForFileName("notes.docx"));
        var stl = ExchangeFormats.ForFileName("arch.stl")!;
        Assert.True(stl.Stored && stl.ParsableInStudio && stl.RoundTripTested);
        var glb = ExchangeFormats.ForFileName("model.glb")!;
        Assert.True(glb.Stored && glb.ParsableInStudio && !glb.RoundTripTested);
    }
}
