using EntityCrypt.Core.Attributes;

namespace VisualStorage.Models;

/// <summary>
/// جدول المهام الرئيسية - الطبقة الأولى
/// </summary>
[EncryptedTable(LayerIndex = 1, Description = "Main Tasks Layer")]
public class MainTask
{
    public Guid MainTaskID { get; set; } = Guid.NewGuid();

    [EncryptedProperty]
    public required string InstanceKey { get; set; }

    [EncryptedProperty(Searchable = true)]
    public required string Name { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime LastModifiedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public List<ParentTask> ParentTasks { get; set; } = new();
}

/// <summary>
/// جدول المهام الفرعية - الطبقة الثانية
/// </summary>
[EncryptedTable(LayerIndex = 2, ParentLayerName = "MainTask", Description = "Parent Tasks Layer")]
public class ParentTask
{
    public Guid ParentTaskID { get; set; } = Guid.NewGuid();

    public Guid MainTaskID { get; set; }

    [EncryptedProperty]
    public required string InstanceKey { get; set; }

    [EncryptedProperty]
    public int ParentTaskLevel { get; set; }

    [EncryptedProperty]
    public Guid? ParentTaskParentID { get; set; }

    [EncryptedProperty(Searchable = true)]
    public required string Name { get; set; }

    [EncryptedProperty]
    public required string Status { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime LastModifiedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public MainTask? MainTask { get; set; }
    public List<SubTask> SubTasks { get; set; } = new();
}

/// <summary>
/// جدول المهام الفرعية الفرعية - الطبقة الثالثة
/// </summary>
[EncryptedTable(LayerIndex = 3, ParentLayerName = "ParentTask", Description = "Sub Tasks Layer")]
public class SubTask
{
    public Guid SubTaskID { get; set; } = Guid.NewGuid();

    public Guid ParentTaskID { get; set; }

    [EncryptedProperty]
    public required string InstanceKey { get; set; }

    [EncryptedProperty]
    public int SubTaskLevel { get; set; }

    [EncryptedProperty(Searchable = true)]
    public required string Name { get; set; }

    [EncryptedProperty]
    public required string Status { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime LastModifiedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public ParentTask? ParentTask { get; set; }
}

/// <summary>
/// جدول معلومات العرض المرئي - الطبقة الرابعة
/// </summary>
[EncryptedTable(LayerIndex = 4, ParentLayerName = "SubTask", Description = "Task View Metadata Layer")]
public class TaskViewMeta
{
    public Guid TaskID { get; set; }

    [EncryptedProperty]
    public required string TaskType { get; set; }

    [EncryptedProperty]
    public required string InstanceKey { get; set; }

    [EncryptedProperty]
    public double XPosition { get; set; }

    [EncryptedProperty]
    public double YPosition { get; set; }

    [EncryptedProperty]
    public double Width { get; set; }

    [EncryptedProperty]
    public double Height { get; set; }

    [EncryptedProperty]
    public required string Color { get; set; }

    [EncryptedProperty]
    public string? IconRef { get; set; }
}

/// <summary>
/// جدول تعليمات DOM - الطبقة الخامسة
/// </summary>
[EncryptedTable(LayerIndex = 5, ParentLayerName = "TaskViewMeta", Description = "DOM Layout Instructions Layer")]
public class DomLayoutInstruction
{
    public Guid InstructionID { get; set; } = Guid.NewGuid();

    public Guid TaskID { get; set; }

    [EncryptedProperty]
    public required string InstanceKey { get; set; }

    [EncryptedProperty]
    public string? AnimationType { get; set; }

    [EncryptedProperty]
    public string? AnimationDuration { get; set; }

    [EncryptedProperty]
    public string? HoverEffect { get; set; }

    [EncryptedProperty]
    public string? ClickEffect { get; set; }

    [EncryptedProperty]
    public string? ConnectionStyle { get; set; }

    [EncryptedProperty]
    public string? ConnectionColor { get; set; }

    [EncryptedProperty(IsSensitive = true)]
    public string? CustomCSS { get; set; }

    [EncryptedProperty(IsSensitive = true)]
    public string? CustomJS { get; set; }
}
