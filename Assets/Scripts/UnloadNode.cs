// In Assets/Scripts/UnloadNode.cs
using System;
using UnityEngine;

public class UnloadNode : BaseNode
{
    [Header("Unload Configuration")]
    public float BaseUnloadingTime = 0.8f;
    public Func<float> UnloadingTimeSampler { get; set; }

    public override void Initialize(SimulationEngine sim)
    {
        base.Initialize(sim);
        if (UnloadingTimeSampler == null)
        {
            UnloadingTimeSampler = () => BaseUnloadingTime;
        }
    }

    protected override void RequestWorkerForEntity(Entity entity, float currentTime, float setupDuration)
    {
        // === STEP 1: Make sure the queues exist for this entity type ===
        EnsureQueuesExistForType(entity.TypeName);

        // === STEP 2: Add entity to waiting-for-worker queue (THIS IS THE CRITICAL MISSING LINE) ===
        entitiesWaitingForWorker[entity.TypeName].Add(entity);

        float serviceDuration = UnloadingTimeSampler() * entity.GetServiceTimeMultiplier(this.NodeId);
        float totalDuration = serviceDuration + setupDuration;

        if (simulator.config.EnableVisualsAndLogs)
        {
            if (setupDuration > 0)
            {
                SimLogger.Log(currentTime, $"[{NodeId}] INCURRING SETUP of {setupDuration:F2}s to switch from '{LastProcessedTypeName}' to '{entity.TypeName}'.");
            }
            SimLogger.Log(currentTime, $"[{NodeId}] Unloading Entity {entity.Id} (Type: {entity.TypeName}) - Service: {serviceDuration:F2}s, Setup: {setupDuration:F2}s, TOTAL DURATION: {totalDuration:F2}s");
        }

        // FIX: Create the TaskDetails and Task objects using the correct constructors and enums.
        var taskDetails = new TaskDetails(entity, this, Task.TaskType.UNLOAD, totalDuration, this.NodeId);
        var unloadTask = new Task(Task.TaskType.UNLOAD, entity, this, currentTime, totalDuration, taskDetails);

        SimLogger.Log(currentTime, $"NODE {NodeId}: Requested worker for UNLOADING Entity #{entity.Id}. Task: {unloadTask.Type}, Duration: {totalDuration:F2}");
        simulator.RequestTask(unloadTask);
    }

    // This is now the ONLY HandleUnloadComplete method
    public void HandleUnloadComplete(Entity entity, float currentTime, object details)
    {
        if (entity.TypeName == "FinalProduct")
        {
            SimLogger.Log(currentTime, $"[FINALPRODUCT DEBUG] {NodeId}: FinalProduct#{entity.Id} unload complete. About to call base.HandleDeparture.");
        }

        if (details is TaskDetails taskDetails)
        {
            AddToCumulativeServiceTime(taskDetails.Duration, entity.TypeName);
            simulator.WorkerPool.ReleaseWorker(taskDetails.WorkerId);
        }
        else
        {
            SimLogger.Log(currentTime, $"[{NodeId}] ERROR: HandleUnloadComplete received details of the wrong type or null!");
        }

        HandleDeparture(entity, currentTime);

        if (entity.TypeName == "FinalProduct")
        {
            SimLogger.Log(currentTime, $"[FINALPRODUCT DEBUG] {NodeId}: HandleDeparture completed for FinalProduct#{entity.Id}");
        }
    }

    public override void UpdateVisuals()
    {
        var visualizer = simulator?.GetNodeVisualizer(NodeId);
        visualizer?.UpdateUIDisplay(CurrentQueueSize, CurrentServerLoad, ServerCapacity);
    }
}