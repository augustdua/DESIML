// In Assets/Scripts/NodeStatsByType.cs
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[System.Serializable]
public class NodeStatsByType
{
    public int totalEntitiesQueued = 0;
    public int totalEntitiesServed = 0;
    public float cumulativeServiceTime = 0f;
    public float cumulativeTimeInQueue = 0f;
    public float cumulativeQueueLength = 0f;
    public float lastStateChangeTime = 0f;

    // NEW: Track individual service times and queue wait times for more detailed statistics
    public List<float> serviceTimes = new List<float>();
    public List<float> queueWaitTimes = new List<float>();

    // Enhanced calculation methods
    public float GetAverageServiceTime() => serviceTimes.Count > 0 ? serviceTimes.Average() : 0f;
    public float GetAverageQueueWaitTime() => queueWaitTimes.Count > 0 ? queueWaitTimes.Average() : 0f;
    public float GetUtilization(float totalTime, int serverCapacity) =>
        totalTime > 0 && serverCapacity > 0 ? cumulativeServiceTime / (totalTime * serverCapacity) : 0f;
    public float GetAverageQueueLength(float totalTime) =>
        totalTime > 0 ? cumulativeQueueLength / totalTime : 0f;

    // Keep your existing method for backward compatibility
    public NodeStats CalculateFinalStats(float simMaxTime)
    {
        float utilization = (simMaxTime > 0 && totalEntitiesServed > 0) ? cumulativeServiceTime / simMaxTime : 0;
        float avgQueueLength = (simMaxTime > 0) ? cumulativeQueueLength / simMaxTime : 0;
        float avgTimeInQueue = (totalEntitiesQueued > 0) ? cumulativeTimeInQueue / totalEntitiesQueued : 0;
        return new NodeStats
        {
            Utilization = utilization,
            AvgQueueLength = avgQueueLength,
            AvgTimeInQueue = avgTimeInQueue
        };
    }

    public void Reset()
    {
        cumulativeQueueLength = 0f;
        cumulativeServiceTime = 0f;
        cumulativeTimeInQueue = 0f;
        totalEntitiesQueued = 0;
        totalEntitiesServed = 0;
        lastStateChangeTime = 0f;
        serviceTimes.Clear();
        queueWaitTimes.Clear();
    }
}

// NEW: Add this class for detailed node statistics
[System.Serializable]
public class DetailedNodeStats
{
    public Dictionary<string, NodeStatsByType> StatsByType = new Dictionary<string, NodeStatsByType>();
    public NodeStats OverallStats;
    public string NodeId;
    public float TotalSimulationTime;
}