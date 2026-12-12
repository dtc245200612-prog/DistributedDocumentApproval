namespace Shared;
public record DocumentEvent(string EventId, string DocumentId, string Title, string Creator, string Approver, string Status, string Actor, string Note, string OccurredAt);
