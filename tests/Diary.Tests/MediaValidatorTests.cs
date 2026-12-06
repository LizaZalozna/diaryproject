using Diary.Core;
using Diary.Core.Media;

namespace Diary.Tests;

public class MediaValidatorTests
{
    private readonly MediaValidator _validator = new();

    [Theory]
    [InlineData("photo.jpg", MediaKind.Photo)]
    [InlineData("PHOTO.PNG", MediaKind.Photo)]
    [InlineData("clip.mp4", MediaKind.Video)]
    [InlineData("voice.mp3", MediaKind.Audio)]
    public void SupportedFile_ReturnsKind(string fileName, MediaKind expected)
    {
        Assert.Equal(expected, _validator.Validate(fileName, 1024));
    }

    [Theory]
    [InlineData("script.exe")]
    [InlineData("noextension")]
    [InlineData("")]
    [InlineData(null)]
    public void UnsupportedType_Throws(string? fileName)
    {
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(fileName, 1024));
        Assert.Equal("This file type is not supported", ex.Message);
    }

    [Fact]
    public void EmptyFile_Throws()
    {
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate("photo.jpg", 0));
        Assert.Equal("The file is empty", ex.Message);
    }

    [Fact]
    public void FileOfMaxSize_IsAccepted()
    {
        Assert.Equal(MediaKind.Photo, _validator.Validate("photo.jpg", MediaValidator.MaxFileBytes));
    }

    [Fact]
    public void FileOverMaxSize_Throws()
    {
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate("photo.jpg", MediaValidator.MaxFileBytes + 1));
        Assert.Equal("File must be 20 MB or smaller", ex.Message);
    }

    [Theory]
    [InlineData("a.jpeg", "image/jpeg")]
    [InlineData("a.webm", "video/webm")]
    [InlineData("a.bin", "application/octet-stream")]
    public void ContentTypeFor_ReturnsMimeType(string fileName, string expected)
    {
        Assert.Equal(expected, MediaValidator.ContentTypeFor(fileName));
    }
}
