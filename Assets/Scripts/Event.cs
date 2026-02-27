// In Scripts/Event.cs
using System;

public class Event : IComparable<Event>
{
    public float Time { get; set; }
    public string EventType { get; private set; }
    public Entity EntityRef { get; private set; }
    public string NodeId { get; private set; }
    public TaskDetails Details { get; private set; }

    public Event(float time, string eventType, Entity entityRef, string nodeId = null, TaskDetails details = null)
    {
        Time = time;
        EventType = eventType;
        EntityRef = entityRef;
        NodeId = nodeId;
        Details = details;
    }

    public int CompareTo(Event other)
    {
        if (other == null) return 1;
        int timeComparison = Time.CompareTo(other.Time);
        if (timeComparison != 0) return timeComparison;

        // Tie-breaker: prioritize by entity priority if available
        if (EntityRef?.GetPriority() != other.EntityRef?.GetPriority())
        {
            return other.EntityRef?.GetPriority().CompareTo(EntityRef?.GetPriority()) ?? 0;
        }

        return 0;
    }

    public override string ToString()
    {
        string entityStr = EntityRef != null ? $"{EntityRef.Id}({EntityRef.TypeName})" : "None";
        string detailsStr = Details != null ? $"Duration:{Details.Duration:F2}" : "NoDetails";
        return $"Event(T:{Time:F2}, Type:{EventType}, E:{entityStr}, N:{NodeId}, D:{detailsStr})";
    }
}