// In Assets/Scripts/TrolleyPool.cs
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class TrolleyPool
{
    private readonly Queue<Trolley> availableTrolleys = new Queue<Trolley>();
    private readonly List<Trolley> allTrolleys = new List<Trolley>(); // Track all trolleys for ID lookup
    private readonly SimulationEngine simulator;

    public TrolleyPool(int numTrolleys, SimulationEngine sim)
    {
        this.simulator = sim;
        for (int i = 0; i < numTrolleys; i++)
        {
            var trolley = new Trolley(i);
            availableTrolleys.Enqueue(trolley);
            allTrolleys.Add(trolley); // Keep reference for ID lookup
        }
        Debug.Log($"TrolleyPool Initialized: {numTrolleys} trolleys, {availableTrolleys.Count} available.");
    }

    public Trolley RequestTrolley()
    {
        if (availableTrolleys.Count > 0)
        {
            return availableTrolleys.Dequeue();
        }
        return null; // No trolleys available
    }

    public void ReleaseTrolley(Trolley trolley)
    {
        if (trolley != null)
        {
            availableTrolleys.Enqueue(trolley);
        }
    }

    // ADD THIS METHOD - needed for TransportNode
    public Trolley GetTrolleyById(int id)
    {
        return allTrolleys.FirstOrDefault(t => t.Id == id);
    }

    // Optional: Get current availability count
    public int AvailableCount => availableTrolleys.Count;
}

// You may need to create this simple Trolley class in its own file, Trolley.cs
// if you haven't already.
public class Trolley
{
    public int Id { get; private set; }

    public Trolley(int id)
    {
        this.Id = id;
    }

    public override string ToString()
    {
        return $"Trolley {Id}";
    }
}