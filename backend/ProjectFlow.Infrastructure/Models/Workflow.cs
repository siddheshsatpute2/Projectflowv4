namespace ProjectFlow.Infrastructure.Models;

public class Notification
{
    public long Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string? Link { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class ApprovalRequest
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid? ProjectId { get; set; }
    /// <summary>PurchaseOrder | ProjectStage | QualityInspection | Dispatch | Invoice</summary>
    public string EntityType { get; set; } = "";
    public Guid EntityId { get; set; }
    public string Title { get; set; } = "";
    public string? Notes { get; set; }
    /// <summary>Pending | Approved | Rejected</summary>
    public string Status { get; set; } = "Pending";
    public Guid RequestedBy { get; set; }
    public DateTime RequestedAtUtc { get; set; }
    public Guid? DecidedBy { get; set; }
    public DateTime? DecidedAtUtc { get; set; }
    public string? DecisionNotes { get; set; }
}

public class Document
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid? ProjectId { get; set; }
    public string EntityType { get; set; } = "";
    public Guid? EntityId { get; set; }
    public string FileName { get; set; } = "";
    public string StoredPath { get; set; } = "";
    public string ContentType { get; set; } = "application/octet-stream";
    public long SizeBytes { get; set; }
    public int Version { get; set; } = 1;
    public Guid UploadedBy { get; set; }
    public DateTime UploadedAtUtc { get; set; }
}

public class QualityInspection
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid? ProjectStageId { get; set; }
    public string InspectionNumber { get; set; } = "";
    public DateTime InspectionDate { get; set; }
    /// <summary>Passed | Failed | Pending</summary>
    public string Result { get; set; } = "Pending";
    public string? Remarks { get; set; }
    public Guid InspectedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>Incoming | InProcess | Final</summary>
    public string InspectionStage { get; set; } = "InProcess";
    public Guid? WorkOrderId { get; set; }
    public Guid? InspectorId { get; set; }
    public string? Parameters { get; set; }
    public string? RequiredSpec { get; set; }
    public string? ActualMeasurement { get; set; }
}

/// <summary>Non-conformance report (NCR): a failed inspection with its corrective / preventive action.</summary>
public class NonConformance
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid? InspectionId { get; set; }
    public string NcrNumber { get; set; } = "";
    public string Description { get; set; } = "";
    /// <summary>Minor | Major | Critical</summary>
    public string Severity { get; set; } = "Major";
    /// <summary>Open | CorrectiveAction | Closed</summary>
    public string Status { get; set; } = "Open";
    public string? CorrectiveAction { get; set; }
    public string? PreventiveAction { get; set; }
    public Guid? AssignedToUserId { get; set; }
    public Guid RaisedBy { get; set; }
    public DateTime RaisedAtUtc { get; set; }
    public Guid? ClosedBy { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
}
