// In Assets/Scripts/TransportNode.cs
using System;
using UnityEngine;

public class TransportNode : BaseNode
{
    [Header("Transport Configuration")]
    public float BaseTravelTime = 2.0f;
    public Func<float> TravelTimeSampler { get; set; }

    public override void Initialize(SimulationEngine sim)
    {
        base.Initialize(sim);
        if (TravelTimeSampler == null)
        {
            TravelTimeSampler = () => BaseTravelTime;
        }
    }

    protected override void RequestWorkerForEntity(Entity entity, float currentTime, float setupDuration)
    {
        // === STEP 1: Make sure the queues exist for this entity type ===
        EnsureQueuesExistForType(entity.TypeName);

        // === STEP 2: Add entity to waiting-for-worker queue (THIS IS THE CRITICAL MISSING LINE) ===
        entitiesWaitingForWorker[entity.TypeName].Add(entity);

        float serviceDuration = TravelTimeSampler() * entity.GetServiceTimeMultiplier(this.NodeId);
        float totalDuration = serviceDuration + setupDuration;

        if (simulator.config.EnableVisualsAndLogs)
        {
            if (setupDuration > 0)
            {
                SimLogger.Log(currentTime,$"[{NodeId}] INCURRING SETUP of {setupDuration:F2}s to handle '{entity.TypeName}'.");
            }
            SimLogger.Log(currentTime, $"[{NodeId}] Transporting Entity {entity.Id} (Type: {entity.TypeName}) - Travel: {serviceDuration:F2}s, Setup: {setupDuration:F2}s, TOTAL DURATION: {totalDuration:F2}s");
        }

        // FIX 1: Create the TaskDetails object correctly.
        var taskDetails = new TaskDetails(entity, this, Task.TaskType.TRANSPORT, totalDuration, this.NodeId);

        // FIX 2: Call the Task constructor with the enum and the details object.
        var transportTask = new Task(Task.TaskType.TRANSPORT, entity, this, currentTime, totalDuration, taskDetails);

        // FIX 3: Use the correct property 'Type' for logging.
        SimLogger.Log(currentTime, $"NODE {NodeId}: Requested worker for TRANSPORTING Entity #{entity.Id}. Task: {transportTask.Type}, Duration: {totalDuration:F2}");

        simulator.RequestTask(transportTask);
    }

    // This is the only HandleTransportComplete method needed.
    public void HandleTransportComplete(Entity entity, float currentTime, object details)
    {
        if (details is TaskDetails taskDetails)
        {
            AddToCumulativeServiceTime(taskDetails.Duration, entity.TypeName);
            simulator.WorkerPool.ReleaseWorker(taskDetails.WorkerId);
        }
        else
        {
            Debug.LogError($"[{NodeId}] ERROR: HandleTransportComplete received details of the wrong type or null!");
        }

        HandleDeparture(entity, currentTime);
    }
}