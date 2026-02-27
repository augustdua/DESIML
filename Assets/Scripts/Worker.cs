using UnityEngine;

public class Worker
{
    public int Id { get; private set; }
    public bool IsIdle { get; private set; } = true;

     public string CurrentLocation { get; set; } = "Home";
    public Task CurrentTask { get; private set; }
    private readonly SimulationEngine _simulator;

    public Worker(int id, SimulationEngine sim)
    {
        this.Id = id;
        this._simulator = sim;
    }

    public void AssignTask(Task task, float currentTime)
    {
        if (task == null) return;
        this.CurrentTask = task;
        this.IsIdle = false;
        this.CurrentLocation = task.LocationNode.NodeId; // Track location
        float completionTime = currentTime + task.Duration;

        // Ensure the worker's ID is set in the details object.
        if (task.Details is TaskDetails details)
        {
            details.WorkerId = this.Id;
        }

        string eventType = task.Type.ToString() + "_COMPLETE";

        // === ADD CRITICAL DEBUG LOGGING ===
        SimLogger.Log(currentTime, $"[WORKER_ASSIGN] Worker #{Id} assigned task {task.Type} for Entity #{task.TargetEntity.Id} at {CurrentLocation}");
        SimLogger.Log(currentTime, $"[WORKER_SCHEDULE] Scheduling {eventType} for Entity #{task.TargetEntity.Id} at time {completionTime:F2} at {CurrentLocation}");

        _simulator.ScheduleEvent(new Event(completionTime, eventType, task.TargetEntity, task.LocationNode.NodeId, (TaskDetails)task.Details));

        // === VERIFY EVENT WAS SCHEDULED ===
        SimLogger.Log(currentTime, $"[WORKER_VERIFY] Event scheduled. Current event queue size: {_simulator.eventQueue.Count}");
    }

    public void CompleteTask()
    {
        _simulator.LogAnimationEvent("WORKER_RELEASED", null, this.CurrentTask?.LocationNode.NodeId);
        this.IsIdle = true;
        this.CurrentTask = null;

        _simulator.config.UpdateWorkerVisualTarget(
            this.Id,
            _simulator.workerHomeLocation.position
        );
    }
}