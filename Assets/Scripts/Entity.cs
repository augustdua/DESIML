using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Represents a single item (part, product) moving through the simulation.
/// </summary>
public class Entity
{
    private static int _nextId = 0;
    public int Id { get; private set; }
    // Add these new properties for splitting/merging support
    public int OrderId { get; set; }                    // Groups entities from same original order
    public List<int> ParentEntityIds { get; set; } = new List<int>();  // For entities with parents (can be multiple for merging)
    public List<int> ChildEntityIds { get; set; } = new List<int>();   // For parent entities, track children
    public int BatchId { get; set; } = -1;             // For grouping entities for merging operations (-1 = no batch)

    // This is the correct property to access the entity's type information.
    public EntityType Type { get; private set; }

    public int ProcessStepIndex { get; set; } = 0;

    // Properties for statistics and state tracking
    public float CreationTime { get; set; }
    public string CurrentNodeId { get; set; }
    public float TimeEnteredQueue { get; set; }
    public float TimeEnteredService { get; set; }

    public int TagId { get; private set; } = -1;
    public string TypeName => Type.Name;

    /// <summary>
    /// Creates a new entity. An EntityType must be provided.
    /// </summary>
    public Entity(EntityType entityType)
    {
        this.Id = _nextId++;
        this.Type = entityType ?? EntityType.Default;
        this.CreationTime = 0; // Should be set by the creator, like the SourceNode
    }

    // Helper methods to access type-specific data
    public float GetServiceTimeMultiplier(string machineId) => Type.GetServiceTimeMultiplier(machineId);
    public Color GetVisualColor() => Type.VisualColor;
    public int GetPriority() => Type.Priority;

    // Static methods
    public static void ResetCounter() => _nextId = 1;
    public override string ToString() => $"Entity[Id={Id}, Type={TypeName}, Tag={TagId}]";

    // CONWIP compatibility methods
    public void AssignTag(int tag) => this.TagId = tag;
    public int GetTag() => this.TagId;


}