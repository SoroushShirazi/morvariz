// M03: filename guard (INV-018). Filenames are hostile: the store never trusts them as paths.

using DentalLab.Application.Files;

namespace DentalLab.UnitTests;

public sealed class FileNameSanitizerTests
{
    [Theory]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData("..\\..\\windows\\system32\\evil.exe", "evil.exe")]
    [InlineData("C:\\temp\\scan.stl", "scan.stl")]
    [InlineData("/abs/path/photo.png", "photo.png")]
    public void Directory_components_are_stripped(string input, string expected) =>
        Assert.Equal(expected, FileNameSanitizer.Sanitize(input));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("..")]
    [InlineData(".")]
    public void Empty_or_dot_names_fall_back_to_file(string? input) =>
        Assert.Equal("file", FileNameSanitizer.Sanitize(input));

    [Fact]
    public void Normal_names_survive_untouched() =>
        Assert.Equal("bridge-design v2.stl", FileNameSanitizer.Sanitize("bridge-design v2.stl"));

    [Fact]
    public void Long_names_are_truncated_to_limit()
    {
        var long_name = new string('a', 500) + ".stl";
        var result = FileNameSanitizer.Sanitize(long_name);
        Assert.True(result.Length <= 180);
    }

    [Fact]
    public void Control_characters_are_removed() =>
        Assert.Equal("abc", FileNameSanitizer.Sanitize("a\0b\nc"));
}
