// In Assets/Scripts/ReplicationStats.cs
using System.Collections.Generic;

[System.Serializable]
public class ReplicationStats
{
    public float SystemThroughput;
    public float AverageSojournTime;
    public Dictionary<string, NodeStats> NodeStatistics = new Dictionary<string, NodeStats>();
    // ADD THIS LINE:
    public Dictionary<string, MergeNodeStats> MergeNodeStatistics = new Dictionary<string, MergeNodeStats>();
    // NEW: Enhanced per-type statistics
    public Dictionary<string, DetailedNodeStats> DetailedNodeStatistics = new Dictionary<string, DetailedNodeStats>();
    public Dictionary<string, EntityCompletionStats> CompletionStatsByType = new Dictionary<string, EntityCompletionStats>();
    public Dictionary<string, float> ThroughputByType = new Dictionary<string, float>();
    public Dictionary<string, float> AverageSojournTimeByType = new Dictionary<string, float>();

}