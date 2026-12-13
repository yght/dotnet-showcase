using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace DocumentInbox;

public sealed record Block(string Kind, string Text);

public interface IDocumentReader
{
    Block[] Read(byte[] source);
}

public sealed class DocxReader : IDocumentReader
{
    public Block[] Read(byte[] source)
    {
        if (source.Length > 4 * 1024 * 1024)
            throw new InvalidDataException("Archive exceeds 4 MiB.");
        using var input = new MemoryStream(source, writable: false);
        using var zip = new ZipArchive(input, ZipArchiveMode.Read);
        var part = zip.GetEntry("word/document.xml")
            ?? throw new InvalidDataException("Missing document part.");
        if (part.Length > 2 * 1024 * 1024)
            throw new InvalidDataException("Document XML exceeds 2 MiB.");

        using var stream = part.Open();
        using var xml = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = 2 * 1024 * 1024
        });
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        var body = XDocument.Load(xml).Root?.Element(w + "body")
            ?? throw new InvalidDataException("Missing document body.");
        var blocks = new List<Block>();
        foreach (var p in body.Elements(w + "p"))
        {
            var style = (string?)p.Element(w + "pPr")?.Element(w + "pStyle")?.Attribute(w + "val");
            var text = string.Concat(p.Descendants(w + "t").Select(t => t.Value)).Trim();
            if (text.Length == 0) continue;
            var heading = style is "Heading1" or "Heading2" or "Heading3";
            blocks.Add(new Block(heading ? "heading" : "paragraph", text));
        }
        return blocks.Count > 0 ? blocks.ToArray()
            : throw new InvalidDataException("No supported text.");
    }
}
