namespace Themia.ETax;

// Carriers for log events that must reach an alert sink: a sink such as ExceptionalSerilogSink drops an event with no Exception.
// The message is fixed text plus the document id and an exception type name. The original exception is deliberately not kept (its
// message can hold an address or transport detail), so there is no inner exception either.

internal sealed class TaxDocumentProcessingException(Guid documentId, string failedWith)
    : Exception($"Tax document {documentId} processing aborted: {failedWith}.");

internal sealed class TaxDocumentMarkLostException(Guid documentId)
    : Exception($"Tax document {documentId} was sent but its lease was lost before it could be marked; it will be resent.");
