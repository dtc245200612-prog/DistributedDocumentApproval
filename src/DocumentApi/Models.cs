public enum DocumentStatus { Draft, Submitted, Approved, Rejected }
public record Document(string Id, string Title, string Content, string Creator, string Approver, string Status, string CreatedAt, string UpdatedAt);
public record CreateDocument(string? Title, string? Content, string? Creator, string? Approver);
public record ProcessDocument(string? Actor, string? Note);
