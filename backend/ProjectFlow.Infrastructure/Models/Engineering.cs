namespace ProjectFlow.Infrastructure.Models;

/// <summary>
/// One drawing of a project (design / detail drawing), with its revision and approval state.
/// Revisions are separate rows sharing the same DrawingNumber.
/// </summary>
public class DesignDrawing
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProjectId { get; set; }

    public string DesignNumber { get; set; } = "";
    public string DrawingNumber { get; set; } = "";
    public string Title { get; set; } = "";
    public int Revision { get; set; } = 1;

    public Guid? AssignedEngineerId { get; set; }
    public DateTime? DesignStartDate { get; set; }
    public DateTime? SubmissionDate { get; set; }
    public DateTime? ReleaseDate { get; set; }

    /// <summary>Draft | Submitted | UnderReview | Approved | Rejected | RevisionRequired</summary>
    public string Status { get; set; } = "Draft";

    public string? Remarks { get; set; }

    public Guid? SubmittedBy { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public Guid? ReviewedBy { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public string? RejectionReason { get; set; }
    public string? ApprovalComments { get; set; }

    public Guid CreatedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid? UpdatedBy { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
