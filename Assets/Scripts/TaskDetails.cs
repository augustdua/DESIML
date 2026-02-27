using UnityEngine;

// This class holds all the contextual information about a task.
public class TaskDetails
{
    public Entity TargetEntity { get; }
    public BaseNode LocationNode { get; }
    public Task.TaskType Type { get; }
    public float Duration { get; }
    public string NodeId { get; }
    public int WorkerId { get; set; } // The ID of the worker assigned to this task.

    public TaskDetails(Entity entity, BaseNode locationNode, Task.TaskType type, float duration, string nodeId)
    {
        this.TargetEntity = entity;
        this.LocationNode = locationNode;
        this.Type = type;
        this.Duration = duration;
        this.NodeId = nodeId;
    }
}