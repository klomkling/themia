using System.Text.Json;
using System.Text.Json.Nodes;
using Themia.Pdf.Typst;

namespace Themia.ETax.Withholding;

/// <summary>
/// The Typst document for a withholding certificate under template <see cref="WithholdingTemplates.TypstVersion"/>: the entry point, the
/// <c>data.json</c> and the PDF creation instant. The values are exactly the ones <see cref="WithholdingRenderModel"/> gives the Chromium
/// templates (same labels, same baht/satang split, same words); only the font CSS and the signature data URI are left out.
/// </summary>
internal static class WithholdingTypstData
{
    // The entry point is part of the issued document: a change here changes the bytes of every re-render, so it is a new module version, never an edit.
    internal const string MainSource = "#import \"/themia/wht/v1/wht.typ\": wht-document\n#wht-document(json(\"data.json\"))\n";

    internal static TypstDocument Build(
        WithholdingCertificateSnapshot snapshot, WithholdingCopy copy, WithholdingRenderMode mode, WithholdingSignatureImage? signature)
    {
        // Built without the signature (it would emit a data URI) and without the font CSS (Typst bundles Sarabun).
        var model = WithholdingRenderModel.Build(snapshot, copy, mode, fontCss: string.Empty, signature: null);
        var node = JsonSerializer.SerializeToNode(model)!.AsObject();
        node.Remove("fontCss");
        node["signature"] = signature?.TypstFileName;

        // The issue date at 00:00 UTC, as every Themia Typst document does, so a reader showing the PDF date in UTC shows the issue date.
        var issued = new DateTimeOffset(snapshot.IssueDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var files = signature is null
            ? null
            : new Dictionary<string, byte[]> { [signature.TypstFileName] = signature.CopyBytes() };
        return new TypstDocument(MainSource, node.ToJsonString(), issued, files);
    }
}
