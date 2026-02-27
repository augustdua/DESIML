// In Assets/Scripts/ProcessNode.cs
using System;
using UnityEngine;

public class ProcessNode : BaseNode
{
    public Func<float> ProcessingTimeSampler { get; set; } = () => 5.0f;

    public override void Initialize(SimulationEngine sim)
    {
        base.Initialize(sim);
    }

    protected override void RequestWorkerForEntity(Entity entity, float currentTime, float setupDuration)
    {
        // === STEP 1: Make sure the queues exist for this entity type ===
        EnsureQueuesExistForType(entity.TypeName);

        // === STEP 2: Add entity to waiting-for-worker queue (THIS IS THE CRITICAL MISSING LINE) ===
        entitiesWaitingForWorker[entity.TypeName].Add(entity);

        float serviceDuration = ProcessingTimeSampler() * entity.GetServiceTimeMultiplier(this.NodeId);
        float totalDuration = serviceDuration + setupDuration;

        var taskDetails = new TaskDetails(entity, this, Task.TaskType.PROCESS, totalDuration, this.NodeId);
        var task = new Task(Task.TaskType.PROCESS, entity, this, currentTime, totalDuration, taskDetails);

        SimLogger.Log(currentTime, $"NODE {NodeId}: Requested worker for PROCESSING Entity #{entity.Id}. Task: {task.Type}, Duration: {totalDuration:F2}");
        simulator.RequestTask(task);
    }

    public void HandleProcessComplete(Entity entity, float currentTime, object details)
    {
        if (details is TaskDetails taskDetails)
        {
            AddToCumulativeServiceTime(taskDetails.Duration, entity.TypeName);
            simulator.WorkerPool.ReleaseWorker(taskDetails.WorkerId);
        }
        else
        {
            Debug.LogError($"[{NodeId}] ERROR: HandleProcessComplete received details of the wrong type or null!");
        }
        HandleDeparture(entity, currentTime);
    }
}