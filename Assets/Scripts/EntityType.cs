// In Assets/Scripts/EntityType.cs
// This file should exist in your project.

using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Defines a type of entity/part in the manufacturing system.
/// This class now holds all the configuration data for a specific part type.
/// </summary>
public class EntityType
{
    public string Name { get; }
    public int Priority { get; }
    public Color VisualColor { get; }
    public string Description { get; }

    // Add these new properties after the existing properties
    public List<string> ChildPartTypes { get; private set; } = new List<string>();     // What this part splits into
    public List<string> ParentPartTypes { get; private set; } = new List<string>();   // What parts can create this part
    public List<int> ChildQuantities { get; private set; } = new List<int>();         // How many of each child type

    // --- ADD THIS NEW PROPERTY ---
    public List<string> ProcessPlan { get; private set; }

    // This now holds a specific multiplier for this type.
    private readonly float serviceTimeMultiplier;

    // This can hold routing probabilities for different nodes.
    private readonly Dictionary<string, float> routingProbabilities = new Dictionary<string, float>();

    /// <summary>
    /// Constructor for creating a detailed EntityType.
    /// </summary>
    public EntityType(string name, int priority, float serviceTimeMultiplier, Color visualColor, string description, List<string> processPlan,List<string>childPartTypes = null, List<int> childQuantities = null, List<string> parentPartTypes = null)
    {
        this.Name = name;
        this.Priority = priority;
        this.serviceTimeMultiplier = serviceTimeMultiplier;
        this.VisualColor = visualColor;
        this.Description = description;
        this.ProcessPlan = processPlan; // <-- And assign it here
        this.ChildPartTypes = childPartTypes ?? new List<string>();
        this.ChildQuantities = childQuantities ?? new List<int>();
        this.ParentPartTypes = parentPartTypes ?? new List<string>();
    }

    /// <summary>
    /// Gets the service time multiplier.
    /// </summary>
    public float GetServiceTimeMultiplier(string machineId)
    {
        // This can be expanded later if multipliers depend on the machineId.
        return this.serviceTimeMultiplier;
    }

    /// <summary>
    /// Gets the routing probability for a given destination node ID.
    /// Returns -1f to indicate that the calling node should use its default routing logic.
    /// </summary>
    public float GetRoutingProbability(string destinationNodeId)
    {
        if (routingProbabilities.TryGetValue(destinationNodeId, out float probability))
        {
            return probability;
        }
        // Return -1 to indicate that the default routing logic in the TransportNode should be used.
        return -1.0f;
    }

    /// <summary>
    /// A default EntityType to prevent null reference errors.
    /// </summary>
    public static readonly EntityType Default = new EntityType(
        name: "Default",
        priority: 99,
        serviceTimeMultiplier: 1.0f,
        visualColor: Color.gray,
        description: "A default entity type.",
        processPlan: new List<string>() // Default process plan is empty
    );

    public override string ToString() => $"EntityType: {Name} (Priority: {Priority})";
    public override int GetHashCode() => Name?.GetHashCode() ?? 0;
    public override bool Equals(object obj) => obj is EntityType other && this.Name == other.Name;
}