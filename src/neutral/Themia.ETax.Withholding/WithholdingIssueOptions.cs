namespace Themia.ETax.Withholding;

/// <summary>The app's choice for NEW certificates. A certificate already issued stores its template version and is always printed with it.</summary>
public sealed class WithholdingIssueOptions
{
    /// <summary>
    /// The template version new certificates are issued under. Default <see cref="WithholdingTemplates.CurrentVersion"/>, so upgrading changes
    /// nothing until the app opts in with <see cref="WithholdingTemplates.TypstVersion"/> (6 characters: the template version column must hold it).
    /// </summary>
    public string TemplateVersion { get; set; } = WithholdingTemplates.CurrentVersion;
}
