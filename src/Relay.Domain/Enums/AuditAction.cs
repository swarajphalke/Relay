namespace Relay.Domain.Enums;

public enum AuditAction
{
    Created = 0,
    Updated = 1,
    StatusChanged = 2,
    PriorityChanged = 3,
    Assigned = 4,
    Unassigned = 5,
    CommentAdded = 6,
    InternalNoteAdded = 7,
    AttachmentAdded = 8,
    SlaBreached = 9,
    Deleted = 10,
    Restored = 11,
    UserInvited = 12,
    SlaPolicyUpdated = 13
}
