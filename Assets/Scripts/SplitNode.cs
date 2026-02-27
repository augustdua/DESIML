using System;
using UnityEngine;

/// <summary>
/// A SplitNode represents a processing station that takes one input entity and, after processing,
/// splits it into multiple new child entities based on the parent's EntityType definition.
/// </summary>
public class SplitNode : BaseNode
{
    /// <summary>
    /// A function that returns the time required to complete the main process at this node.
    /// </summary>
    public Func<float> ProcessingTimeSampler { get; set; } = () => 1.0f;

    public override void Initialize(SimulationEngine sim)
    {
        base.Initialize(sim);
        // This machine type is crucial for triggering the splitting logic in the BaseNode.HandleDeparture.
        this.MachineType = MachineType.OneToMany;
    }

    /// <summary>
    /// This method is called by the simulator's event loop when a 'PROCESS_COMPLETE' event occurs.
    /// </summary>
    public void HandleProcessComplete(Entity entity, float currentTime, object details)
    {
        if (details is TaskDetails taskDetails)
        {
            AddToCumulativeServiceTime(taskDetails.Duration, entity.TypeName);
            // This assumes the worker is released by the SimulationEngine or the task itself.
            // If not, you would add: simulator.WorkerPool.ReleaseWorker(taskDetails.WorkerId);
            simulator.WorkerPool.ReleaseWorker(taskDetails.WorkerId);
        }

        // The core logic for departure and splitting is handled by the base class.
        base.HandleDeparture(entity, currentTime);
    }

    /// <summary>
    /// Creates a Task for a worker. This is called by the base class's TryStartProcessing method.
    /// </summary>
    protected override void RequestWorkerForEntity(Entity entity, float currentTime, float setupDuration)
    {
        // === STEP 1: Make sure the queues exist for this entity type ===
        EnsureQueuesExistForType(entity.TypeName);

        // === STEP 2: Add entity to waiting-for-worker queue (THIS IS THE CRITICAL MISSING LINE) ===
        entitiesWaitingForWorker[entity.TypeName].Add(entity);

        float processDuration = ProcessingTimeSampler();
        float totalDuration = processDuration + setupDuration;

        // FIX 1: Create a TaskDetails object using the correct constructor.
        var taskDetails = new TaskDetails(entity, this, Task.TaskType.SPLIT, totalDuration, this.NodeId);

        // FIX 2: Create a new task using the correct enum and passing the details object.
        Task processTask = new Task(Task.TaskType.SPLIT, entity, this, currentTime, totalDuration, taskDetails);

        // FIX 3: Log the task's type using the correct property 'Type'.
        SimLogger.Log(currentTime, $"NODE {NodeId}: Requested worker for SPLITTING Entity #{entity.Id}. Task: {processTask.Type}, Duration: {totalDuration:F2}");

        // Add the task to the central pending task list.
        simulator.RequestTask(processTask);
    }
}