// In Assets/Scripts/WorkerPool.cs
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static UnityEngine.InputSystem.HID.HID;

public class WorkerPool
{
    private readonly List<Worker> _workers = new List<Worker>();
    private readonly SimulationEngine _simulator;

    public int NumWorkers => _workers.Count;
    public int AvailableWorkers => _workers.Count(w => w.IsIdle);

    public WorkerPool(int numWorkers, SimulationEngine sim)
    {
        this._simulator = sim;
        for (int i = 0; i < numWorkers; i++)
        {
            _workers.Add(new Worker(i, sim));
        }

        // --- ADD THIS LINE TO YOUR SCRIPT ---
        // This is the critical diagnostic log we need.
        Debug.Log($"WorkerPool Initialized: {numWorkers} workers, {AvailableWorkers} available.");
    }

    public void ReleaseWorker(int workerId)
    {
        Worker worker = GetWorkerById(workerId);
        if (worker != null && !worker.IsIdle)
        {
            worker.CompleteTask();
            SimLogger.Log(_simulator.CurrentTime, $"[WORKER_RELEASE] Worker #{workerId} released from {worker.CurrentLocation}");

            // IMPORTANT: A worker is free, so check if any tasks are waiting.
            _simulator.AssignAvailableTasks();
        }
    }

    public List<Worker> GetIdleWorkers() => _workers.Where(w => w.IsIdle).ToList();
    public Worker GetWorkerById(int id) => _workers.Find(w => w.Id == id);
    public List<Worker> GetAllWorkers() => _workers;
}