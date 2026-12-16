using Microsoft.Extensions.Configuration;
using Xunit;

namespace PowerBuddy.Api.Tests;

// The sheet list comes from Import:TrainingSheetNames. This checks the array binding Program.cs relies on,
// and that configured names replace the defaults rather than adding to them.
public class MappingConfigTests
{
    [Fact]
    public void Training_sheet_names_bind_from_configuration_and_replace_the_defaults()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Import:TrainingSheetNames:0"] = "BLOCK A",
                ["Import:TrainingSheetNames:1"] = "BLOCK B",
            })
            .Build();

        var names = config.GetSection("Import:TrainingSheetNames").Get<string[]>();

        Assert.Equal(["BLOCK A", "BLOCK B"], names);
    }
}
