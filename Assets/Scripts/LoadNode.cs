using System;
using System.Collections.Generic;
using UnityEngine;

public class LoadNode : BaseNode
{
    [Header("Load Configuration")]
    public float BaseLoadingTime = 1.0f;
    public Func<float> LoadingTimeSampler { get; set; }

    public override void Initialize(SimulationEngine sim)
    {
        base.Initialize(sim);
        if (LoadingTimeSampler == null)
        {
            LoadingTimeSampler = () => BaseLoadingTime;
        }
    }

    protected override void RequestWorkerForEntity(Entity entity, float currentTime, float setupDuration)
    {
        // === STEP 1: Make sure the queues exist for this entity type ===
        EnsureQueuesExistForType(entity.TypeName);

        // === STEP 2: Add entity to waiting-for-worker queue (THIS IS THE CRITICAL MISSING LINE) ===
        entitiesWaitingForWorker[entity.TypeName].Add(entity);
        float serviceDuration = LoadingTimeSampler() * entity.GetServiceTimeMultiplier(this.NodeId);
        float totalDuration = serviceDuration + setupDuration;

        // Create the TaskDetails object using its correct constructor
        var taskDetails = new TaskDetails(entity, this, Task.TaskType.LOAD, totalDuration, this.NodeId);

        // FIX 1: Call the Task constructor using the enum 'Task.TaskType.LOAD' instead of the string "LOAD"
        var task = new Task(Task.TaskType.LOAD, entity, this, currentTime, totalDuration, taskDetails);

        // FIX 2: Log the task's type using the correct property name 'task.Type'
        SimLogger.Log(currentTime, $"NODE {NodeId}: Requested worker for LOADING Entity #{entity.Id}. Task: {task.Type}, Duration: {totalDuration:F2}");
        simulator.RequestTask(task);
    }

    public void HandleLoadComplete(Entity entity, float currentTime, object details)
    {
        if (details is TaskDetails taskDetails)
        {
            AddToCumulativeServiceTime(taskDetails.Duration, entity.TypeName);
            simulator.WorkerPool.ReleaseWorker(taskDetails.WorkerId);
        }
        else
        {
            Debug.LogError($"[{NodeId}] ERROR: HandleLoadComplete received details of the wrong type or null!");
        }

        HandleDeparture(entity, currentTime);
    }
}