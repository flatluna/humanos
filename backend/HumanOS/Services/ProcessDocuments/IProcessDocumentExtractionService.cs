using HumanOS.Contracts.ProcessDocuments;

namespace HumanOS.Services.ProcessDocuments;

public interface IProcessDocumentExtractionService
{
    Task<(RawDocumentExtractionResult Raw, ProcessDocumentStructure Structured)> ExtractAndStructureAsync(
        byte[] pdfBytes,
        string fileName,
        string documentId,
        string? providedProcessName,
        string? processDescription,
        string sourceStoragePath,
        CancellationToken cancellationToken = default,
        string? organizationId = null);

    /// <summary>
    /// Returns the COMPLETE verbatim text of every page in the PDF (no chapter/step interpretation, no AI
    /// call) — used to give downstream LLM analyses (e.g. whole-process skill recommendation) full
    /// coverage of the source document, independent of whatever a chapter/step extraction pass did or did
    /// not capture.
    /// </summary>
    string ExtractFullDocumentText(byte[] pdfBytes, string documentId);
}
