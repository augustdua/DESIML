// In Assets/Scripts/ManufacturingPartTypes.cs

using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static class ManufacturingPartTypes
{
    // In ManufacturingPartTypes.cs
    public static int GetTotalPartTypeCount() => partConfigs.Count;

    private static readonly Dictionary<string, PartTypeConfig> partConfigs = new Dictionary<string, PartTypeConfig>
    {
        // PART 1: Takes the SHORT route
        ["SimplePart"] = new PartTypeConfig
        {
            Name = "SimplePart",
            ArrivalRate = 0.12f,
            Priority = 1, // Highest priority
            ServiceTimeMultiplier = 0.9f,
            VisualColor = new Color(0.2f, 0.8f, 0.2f), // Green
            Description = "A simple part that splits into two components.",
            ProcessPlan = new List<string> { "LC_Load", "LaserCutting_Machine"}, // ← Simplified
            ChildPartTypes = new List<string> { "LeftComponent", "RightComponent" },
            ChildQuantities = new List<int> { 1, 1 }
        },

        // PART 2: Takes the medium route
        ["MediumPart"] = new PartTypeConfig
        {
            Name = "MediumPart",
            ArrivalRate = 0.12f,
            Priority = 1, // Lower priority
            ServiceTimeMultiplier = 1.0f,
            VisualColor = new Color(0.8f, 0.2f, 0.5f), // Purple
            Description = "A complex part that requires both laser cutting and CNC bending.",
            ProcessPlan = new List<string> { "LC_Load", "LaserCutting_Machine", "LC_Unload", "Transport_LC", "CNC_Load", "CNCBending_Machine", "CNC_Unload", "WeldingStation_Load", "WeldingStation_Machine" }
        },

        // PART 2: Takes the LONG route
        ["ComplexPart"] = new PartTypeConfig
        {
            Name = "ComplexPart",
            ArrivalRate = 0.12f,
            Priority = 1, // Lower priority
            ServiceTimeMultiplier = 1.5f,
            VisualColor = new Color(0.8f, 0.2f, 0.8f), // Purple
            Description = "A complex part that requires both laser cutting and CNC bending.",
            ProcessPlan = new List<string> { "LC_Load", "LaserCutting_Machine", "LC_Unload", "Transport_LC", "CNC_Load", "CNCBending_Machine", "CNC_Unload", "WeldingStation_Load", "WeldingStation_Machine" }
        },

        // Add these new part types to the partConfigs dictionary

        // Child parts that result from splitting
        ["LeftComponent"] = new PartTypeConfig
        {
            Name = "LeftComponent",
            ArrivalRate = 0.0f, // Child parts don't arrive independently
            Priority = 1,
            ServiceTimeMultiplier = 0.8f,
            VisualColor = new Color(0.8f, 0.8f, 0.2f), // Yellow
            Description = "Left component created from splitting.",
            ProcessPlan = new List<string> { "LC_Unload", "Transport_LC", "CNC_Load", "CNCBending_Machine", "CNC_Unload", "WeldingStation_Load", "WeldingStation_Machine" }
        },

        ["RightComponent"] = new PartTypeConfig
        {
            Name = "RightComponent",
            ArrivalRate = 0.0f, // Child parts don't arrive independently
            Priority = 1,
            ServiceTimeMultiplier = 0.8f,
            VisualColor = new Color(0.2f, 0.8f, 0.8f), // Cyan
            Description = "Right component created from splitting.",
            ProcessPlan = new List<string> { "LC_Unload", "Transport_LC", "PP_Load", "PowerPress_Machine", "PP_Unload", "Transport_PP_to_CNC", "CNC_Load", "CNCBending_Machine", "CNC_Unload", "WeldingStation_Load", "WeldingStation_Machine" }
        },

        // Add this new entity type after ComplexPart:
        ["FinalProduct"] = new PartTypeConfig
        {
            Name = "FinalProduct",
            ArrivalRate = 0.0f, // Created by merging, not arrivals
            Priority = 1,
            ServiceTimeMultiplier = 1.0f,
            VisualColor = new Color(1.0f, 0.8f, 0.0f), // Gold color
            Description = "Final assembled product from merging 4 components.",
            ProcessPlan = new List<string> { "WeldingStation_Machine", "WeldingStation_Unload", "Sink" }
        },
    };

    public class PartTypeConfig
    {
        public string Name;
        public float ArrivalRate;
        public int Priority;
        public float ServiceTimeMultiplier;
        public Color VisualColor; // Added for visuals
        public string Description;
        // --- ADD THIS LINE ---
        public List<string> ProcessPlan;
        public List<string> ChildPartTypes;
        public List<int> ChildQuantities;
        public List<string> ParentPartTypes;
    }

    /// <summary>
    /// Converts the part type configurations into fully-featured EntityType objects.
    /// </summary>
    public static List<EntityType> ConvertToEntityTypes()
    {
        return partConfigs.Values.Select(config => new EntityType(
            name: config.Name,
            priority: config.Priority,
            serviceTimeMultiplier: config.ServiceTimeMultiplier,
            visualColor: config.VisualColor,
            description: config.Description,
            processPlan: config.ProcessPlan,
            childPartTypes: config.ChildPartTypes,
            childQuantities: config.ChildQuantities,
            parentPartTypes: config.ParentPartTypes
        )).ToList();
    }

    public static Dictionary<string, float> GetArrivalRates() => partConfigs.Where(kvp => kvp.Value.ArrivalRate > 0).ToDictionary(kvp => kvp.Key, kvp => kvp.Value.ArrivalRate);

    public static float GetServiceTimeMultiplier(string partTypeName) => partConfigs.TryGetValue(partTypeName, out var config) ? config.ServiceTimeMultiplier : 1.0f;

    public static int GetPriority(string partTypeName) => partConfigs.TryGetValue(partTypeName, out var config) ? config.Priority : int.MaxValue;

    public static bool ValidateConfiguration()
    {
        if (partConfigs.Count == 0)
        {
            Debug.LogError("No part types configured!");
            return false;
        }

        foreach (var config in partConfigs.Values)
        {
            // Skip validation for child parts (they have ArrivalRate = 0)
            if (config.ArrivalRate == 0.0f)
            {
                Debug.Log($"Skipping arrival rate validation for child part: {config.Name}");
                continue;
            }

            if (config.ArrivalRate <= 0)
            {
                Debug.LogError($"Invalid arrival rate for {config.Name}: {config.ArrivalRate}");
                return false;
            }

            if (config.ServiceTimeMultiplier <= 0)
            {
                Debug.LogError($"Invalid service time multiplier for {config.Name}: {config.ServiceTimeMultiplier}");
                return false;
            }
        }
        return true;
    }

    public static void PrintConfiguration()
    {
        Debug.Log("=== MANUFACTURING PART TYPES CONFIGURATION ===");

        float totalArrivalRate = partConfigs.Values.Sum(c => c.ArrivalRate);
        Debug.Log($"Total System Arrival Rate: {totalArrivalRate:F3} parts/time unit");
        Debug.Log($"Mean Inter-arrival Time: {1.0f / totalArrivalRate:F2} time units");
        Debug.Log("");

        foreach (var config in partConfigs.Values.OrderBy(c => c.Priority))
        {
            float meanInterArrival = 1.0f / config.ArrivalRate;
            float percentageOfTotal = (config.ArrivalRate / totalArrivalRate) * 100f;

            Debug.Log($"[{config.Name}]");
            Debug.Log($"  Priority: {config.Priority}");
            Debug.Log($"  Arrival Rate (λ): {config.ArrivalRate:F3} parts/time unit");
            Debug.Log($"  Mean Inter-arrival: {meanInterArrival:F2} time units");
            Debug.Log($"  Percentage of Traffic: {percentageOfTotal:F1}%");
            Debug.Log($"  Service Time Multiplier: {config.ServiceTimeMultiplier:F2}x");
            Debug.Log($"  Description: {config.Description}");
            Debug.Log("");
        }
        Debug.Log("===============================================");
    }

    public static List<string> GetAllPartTypeNames() => partConfigs.Keys.ToList();

    public static PartTypeConfig GetConfig(string partTypeName) => partConfigs.TryGetValue(partTypeName, out var config) ? config : null;

    public static float GetTotalArrivalRate() => partConfigs.Values.Sum(c => c.ArrivalRate);


}
