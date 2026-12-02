using System.IO.Compression;
using System.Text;
using Themia.Conversations.Internal;
using Xunit;

namespace Themia.Conversations.Tests;

public sealed class DocumentAttachmentTests
{
    private const string Docx = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    private const string Xlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string Pptx = "application/vnd.openxmlformats-officedocument.presentationml.presentation";

    private static byte[] Zip(params string[] entries)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var name in entries)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write("<x/>");
            }
        }

        return stream.ToArray();
    }

    [Theory]
    [InlineData(Docx, "word/document.xml")]
    [InlineData(Xlsx, "xl/workbook.xml")]
    [InlineData(Pptx, "ppt/presentation.xml")]
    public void Matches_ShouldAccept_AnOfficePackageWithItsMainPart(string type, string mainPart) =>
        Assert.True(AttachmentSniffer.Matches(type, Zip("[Content_Types].xml", mainPart, "docProps/core.xml")));

    [Theory]
    [InlineData(Docx, "word/x.txt")]
    [InlineData(Docx, "xl/workbook.xml")]
    [InlineData(Xlsx, "word/document.xml")]
    [InlineData(Pptx, "ppt/slides/slide1.xml")]
    public void Matches_ShouldRefuse_WhenTheMainPartOfTheDeclaredTypeIsMissing(string type, string part) =>
        Assert.False(AttachmentSniffer.Matches(type, Zip("[Content_Types].xml", part)));

    [Fact]
    public void Matches_ShouldRefuse_WhenTheContentTypesPartIsMissing() =>
        Assert.False(AttachmentSniffer.Matches(Docx, Zip("word/document.xml")));

    [Theory]
    [InlineData("word/vbaProject.bin")]
    [InlineData("word/activeX/activeX1.xml")]
    public void Matches_ShouldRefuse_WhenThePackageCarriesMacrosOrActiveX(string extra) =>
        Assert.False(AttachmentSniffer.Matches(Docx, Zip("[Content_Types].xml", "word/document.xml", extra)));

    [Fact]
    public void Matches_ShouldRefuse_WhenBytesPrecedeTheZip()
    {
        var sfx = Encoding.ASCII.GetBytes("MZ stub").Concat(Zip("[Content_Types].xml", "word/document.xml")).ToArray();

        Assert.False(AttachmentSniffer.Matches(Docx, sfx));
    }

    [Fact]
    public void Matches_ShouldRefuse_AnOle2Container_ATruncatedZip_AndTooManyEntries()
    {
        byte[] ole2 = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0, 0];
        var many = new[] { "[Content_Types].xml", "word/document.xml" }.Concat(Enumerable.Range(0, 1001).Select(i => $"word/media/{i}.png")).ToArray();

        Assert.False(AttachmentSniffer.Matches(Docx, ole2));
        Assert.False(AttachmentSniffer.Matches(Docx, Zip("[Content_Types].xml", "word/document.xml")[..30]));
        Assert.False(AttachmentSniffer.Matches(Docx, Zip(many)));
    }

    [Theory]
    [InlineData("text/plain")]
    [InlineData("text/csv")]
    public void Matches_ShouldAcceptUtf8Text_WithOrWithoutABom(string type)
    {
        Assert.True(AttachmentSniffer.Matches(type, "a,b\r\nสวัสดี,2\n\ttab"u8.ToArray()));
        Assert.True(AttachmentSniffer.Matches(type, [0xEF, 0xBB, 0xBF, (byte)'a', (byte)',', (byte)'b']));
    }

    [Theory]
    [InlineData("text/plain")]
    [InlineData("text/csv")]
    public void Matches_ShouldRefuseText_ThatIsBinaryOrNotUtf8(string type)
    {
        Assert.False(AttachmentSniffer.Matches(type, [(byte)'a', 0, (byte)'b']));
        Assert.False(AttachmentSniffer.Matches(type, [(byte)'a', 0x07, (byte)'b']));
        Assert.False(AttachmentSniffer.Matches(type, [0xFF, 0xFE, (byte)'a', 0])); // UTF-16
        Assert.False(AttachmentSniffer.Matches(type, [0xE0, 0xB8])); // truncated UTF-8
        Assert.False(AttachmentSniffer.Matches(type, Zip("[Content_Types].xml", "word/document.xml")));
    }

    [Theory]
    [InlineData("report.html", "text/plain", "report.txt")]
    [InlineData("x.hta", "text/csv", "x.csv")]
    [InlineData("x.exe", Docx, "x.docx")]
    [InlineData("x.svg", Xlsx, "x.xlsx")]
    [InlineData("x", Pptx, "x.pptx")]
    public void Sanitize_ShouldForceTheExtensionOfTheStoredDocumentType(string input, string type, string expected) =>
        Assert.Equal(expected, AttachmentFileName.Sanitize(input, type));

    [Theory]
    [InlineData("image/jpeg")]
    [InlineData("application/pdf")]
    [InlineData(Docx)]
    [InlineData("text/csv")]
    public void IsSupported_ShouldBeTrue_ForEveryTypeTheTableCanVerify(string type) => Assert.True(AttachmentTypes.IsSupported(type));

    [Theory]
    [InlineData("text/html")]
    [InlineData("application/msword")]
    [InlineData("application/vnd.ms-word.document.macroEnabled.12")]
    [InlineData("application/vnd.openxmlformats-officedocument.wordprocessingml.document.macroenabled")]
    public void IsSupported_ShouldBeFalse_ForALegacyMacroOrRenderableType(string type) => Assert.False(AttachmentTypes.IsSupported(type));
}
