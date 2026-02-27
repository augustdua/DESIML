// In Assets/Scripts/SinkNode.cs
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class SinkNode : BaseNode
{
    public string SourceNodeId { get; set; }  // Keep for backward compatibility, but not used in push system

    // --- Statistics Collection ---
    public List<float> sojournTimes = new List<float>();
    public int TotalCompleted { get; private set; }
    public int rewardSinceLastStep = 0; // For RL reward tracking

    // ENHANCED: Track completions by entity type
    private Dictionary<string, List<float>> sojournTimesByType = new Dictionary<string, List<float>>();
    private Dictionary<string, int> completionCountByType = new Dictionary<string, int>();

    public override void Initialize(SimulationEngine sim)
    {
        base.Initialize(sim);
        sojournTimes.Clear();
        TotalCompleted = 0;
        rewardSinceLastStep = 0;

        // ENHANCED: Initialize type-specific tracking
        sojournTimesByType.Clear();
        completionCountByType.Clear();
    }

    protected override void RequestWorkerForEntity(Entity entity, float currentTime, float setupDuration)
    {
        // Sink doesn't need workers - entities are immediately processed upon arrival
    }

    // In Assets/Scripts/SinkNode.cs - REPLACE your HandleArrival method with this:

    public override void HandleArrival(Entity entity, float currentTime)
    {
        // ADD DEBUG FOR ALL ENTITIES
        SimLogger.Log(currentTime,$"[SINK DEBUG] Entity#{entity.Id} ({entity.TypeName}) arrived at sink. Total so far: {TotalCompleted + 1}");

        entity.CurrentNodeId = this.NodeId;

        // Calculate sojourn time
        float sojournTime = currentTime - entity.CreationTime;
        sojournTimes.Add(sojournTime);
        TotalCompleted++;
        rewardSinceLastStep++; // Increment reward for RL

        // ENHANCED: Track by entity type
        if (!sojournTimesByType.ContainsKey(entity.TypeName))
        {
            sojournTimesByType[entity.TypeName] = new List<float>();
            completionCountByType[entity.TypeName] = 0;
        }

        sojournTimesByType[entity.TypeName].Add(sojournTime);
        completionCountByType[entity.TypeName]++;

        simulator.LogAnimationEvent("ENTITY_COMPLETED", entity.Id, NodeId);
        simulator.DestroyEntityVisual(entity.Id);

        SimLogger.Log(currentTime,$"[Time: {currentTime:F2}] Entity {entity.Id} (Type: {entity.TypeName}) completed. " +
                  $"Sojourn time: {sojournTime:F2}. Total completed: {TotalCompleted}");

        // SPECIAL HANDLING FOR FINALPRODUCTS
        if (entity.TypeName == "FinalProduct")
        {
            SimLogger.Log(currentTime,$"[FINALPRODUCT DEBUG] SINK: FinalProduct#{entity.Id} ARRIVED AT SINK!");
            SimLogger.Log(currentTime,$"[FINALPRODUCT DEBUG] SINK: Creation time: {entity.CreationTime}, Current time: {currentTime}");
            SimLogger.Log(currentTime,$"[FINALPRODUCT DEBUG] SINK: Total FinalProducts completed: {completionCountByType.GetValueOrDefault("FinalProduct", 0)}");

            RLManager.Instance?.FinalProductCompleted();
        }

        // CHECK IF EPISODE SHOULD END
        CheckForEpisodeEnd(currentTime);
    }

    // ADD THIS NEW METHOD to check episode ending conditions
    private void CheckForEpisodeEnd(float currentTime)
    {
        // Get expected total from batch configuration
        int expectedTotal = GetExpectedBatchTotal();

        Debug.Log($"[EPISODE DEBUG] Sink check: {TotalCompleted}/{expectedTotal} completed");

        // END EPISODE CONDITIONS:
        bool shouldEnd = false;
        string reason = "";

        // Condition 1: All batch entities completed
        if (TotalCompleted >= expectedTotal)
        {
            shouldEnd = true;
            reason = $"All {expectedTotal} batch entities completed";
        }

        // Condition 2: Time limit reached
        else if (currentTime >= simulator.config.SimMaxTime)
        {
            shouldEnd = true;
            reason = "Time limit reached";
        }

        //// Condition 3: All queues empty + some entities completed + no pending events
        //else if (TotalCompleted > 0 &&
        //         simulator.GetTotalQueueLength() == 0 &&
        //         simulator.GetPendingTasks().Count == 0) // Allow for current event
        //{
        //    shouldEnd = true;
        //    reason = "All entities processed through system";
        //}

        if (shouldEnd)
        {
            SimLogger.Log(currentTime,$"[EPISODE DEBUG] *** EPISODE ENDING *** Reason: {reason}");
            SimLogger.Log(currentTime,$"[EPISODE DEBUG] Final stats: {TotalCompleted} completed, Time: {currentTime:F2}");

            // End all agent episodes
            RLManager.Instance?.EndAllEpisodes(reason);
        }
    }

    // ADD THIS METHOD to calculate expected batch total
    private int GetExpectedBatchTotal()
    {
       
        return 35; 
    }

    // ENHANCE the Reset method
    public override void Reset()
    {
        base.Reset();
        TotalCompleted = 0;
        sojournTimes.Clear();
        rewardSinceLastStep = 0;
        sojournTimesByType.Clear();
        completionCountByType.Clear();
        Debug.Log("[SINK DEBUG] Sink reset for new episode");
    }
    public Dictionary<string, EntityCompletionStats> GetCompletionStatsByType()
    {
        var stats = new Dictionary<string, EntityCompletionStats>();

        foreach (var kvp in sojournTimesByType)
        {
            var entityType = kvp.Key;
            var times = kvp.Value;

            if (times.Count > 0)
            {
                stats[entityType] = new EntityCompletionStats
                {
                    TotalCompleted = times.Count,
                    AverageSojournTime = times.Average(),
                    MinSojournTime = times.Min(),
                    MaxSojournTime = times.Max()
                };
            }
        }

        return stats;
    }

    // Enhanced method for debugging - shows breakdown by entity type
    public void LogCompletionSummary(float currentTime)
    {
        if (!simulator.config.EnableVisualsAndLogs) return;

        var message = $"[Time: {currentTime:F2}] Sink Completion Summary:\n";
        message += $"  Total Completed: {TotalCompleted}\n";
        message += $"  Overall Avg Sojourn Time: {(sojournTimes.Count > 0 ? sojournTimes.Average() : 0):F2}\n";

        foreach (var kvp in completionCountByType)
        {
            var type = kvp.Key;
            var count = kvp.Value;
            var avgTime = sojournTimesByType[type].Average();
            message += $"    {type}: {count} completed, Avg Sojourn: {avgTime:F2}\n";
        }

        Debug.Log(message);
    }

    // --- Reset method for RL episodes ---
    public void ResetForNewEpisode()
    {
        TotalCompleted = 0;
        sojournTimes.Clear();
        rewardSinceLastStep = 0;
        sojournTimesByType.Clear();
        completionCountByType.Clear();
    }

    public override string GetStatistics()
    {
        var typeBreakdown = string.Join(", ", completionCountByType.Select(kvp => $"{kvp.Key}:{kvp.Value}"));
        return $"{NodeId}: Completed={TotalCompleted}, AvgSojourn={sojournTimes.Average():F2}, Types=[{typeBreakdown}]";
    }
}

// Helper class for entity completion statistics
[System.Serializable]
public class EntityCompletionStats
{
    public int TotalCompleted;
    public float AverageSojournTime;
    public float MinSojournTime;
    public float MaxSojournTime;
}