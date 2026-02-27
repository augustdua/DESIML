// In Assets/Scripts/MergeNodeStats.cs
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[System.Serializable]
public class ComponentFlowStats
{
    public string ComponentType;
    public int ComponentsConsumed = 0;
    public List<float> FlowTimes = new List<float>(); // Time from arrival to consumption
    public List<float> ArrivalTimes = new List<float>();
    public List<float> ConsumptionTimes = new List<float>();

    public float GetAverageFlowTime() => FlowTimes.Count > 0 ? FlowTimes.Average() : 0f;
    public int ComponentsInSystem { get; set; } = 0; // Currently in overflow + staging
}

[System.Serializable]
public class BOMAssemblyStats
{
    public int CompleteBOMsCreated = 0;
    public List<float> BOMAssemblyTimes = new List<float>(); // Time from "BOM possible" to "BOM created"
    public List<float> BOMCreationTimes = new List<float>();
    public float TotalBOMProcessingTime = 0f; // Actual server time processing BOMs

    public float GetBOMAssemblyRate(float totalTime) => totalTime > 0 ? CompleteBOMsCreated / totalTime : 0f;
    public float GetAverageBOMAssemblyTime() => BOMAssemblyTimes.Count > 0 ? BOMAssemblyTimes.Average() : 0f;
    public float GetServerUtilization(float totalTime) => totalTime > 0 ? TotalBOMProcessingTime / totalTime : 0f;
}

[System.Serializable]
public class MergeNodeStats
{
    public string NodeId;
    public Dictionary<string, ComponentFlowStats> ComponentStats = new Dictionary<string, ComponentFlowStats>();
    public BOMAssemblyStats BOMStats = new BOMAssemblyStats();
    public float TotalSimulationTime;

    // Resource analysis
    public string GetLimitingComponent()
    {
        if (ComponentStats.Count == 0) return "None";
        return ComponentStats.OrderByDescending(kvp => kvp.Value.GetAverageFlowTime())
                            .First().Key;
    }

    public float GetIdleTimeDueToIncompleteBOMs(float totalTime)
    {
        return totalTime - BOMStats.TotalBOMProcessingTime;
    }

    public Dictionary<string, int> GetComponentBalance()
    {
        return ComponentStats.ToDictionary(
            kvp => kvp.Key,
            kvp => kvp.Value.ComponentsInSystem
        );
    }
}