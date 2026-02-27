public class Task
{
    private static int _nextId = 0;
    public int Id { get; private set; }

    // FIX: Added 'MERGE' to the enum
    public enum TaskType { LOAD, UNLOAD, PROCESS, SPLIT, TRANSPORT, MERGE }

    public TaskType Type { get; }
    public Entity TargetEntity { get; }
    public BaseNode LocationNode { get; }
    public float CreationTime { get; }
    public float Duration { get; }
    public object Details { get; private set; }

    public Task(TaskType type, Entity entity, BaseNode location, float creationTime, float duration, object details = null)
    {
        this.Id = _nextId++;
        this.Type = type;
        this.TargetEntity = entity;
        this.LocationNode = location;
        this.CreationTime = creationTime;
        this.Duration = duration;
        this.Details = details;
    }

    public static void ResetCounter() => _nextId = 0;
}