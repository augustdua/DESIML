//// In Assets/Scripts/Simulator.cs

//using UnityEngine;
//using System;
//using System.Collections;
//using System.Collections.Generic;
//using System.Linq;
//using System.Text;
//using static UnityEngine.Rendering.STP;
//using System.Diagnostics.Tracing;
//using Unity.VisualScripting;
//using UnityEngine.Rendering;
//using static Simulator;

///// <summary>
///// The main controller for the simulation. Attach this to a GameObject in your scene.
///// This single file contains the complete logic for running simulations and collecting statistics.
///// </summary>
//public class Simulator : MonoBehaviour
//{
//    // This makes this script globally accessible for visual components, like visualizers.
//    public static Simulator Instance { get; private set; }

//    [Header("Simulation Speed")]
//    [Range(0.001f, 1.0f)]
//    public float EventDelay = 0.01f; // Lower = faster

//    [Header("Experiment Control")]
//    [Tooltip("Check this to run ONE slow, VISUAL replication. Uncheck to run MANY FAST, NON-VISUAL replications.")]
//    public bool EnableVisualsAndLogs = true; // Defaulting to true for clarity.
//    [Tooltip("How many times to run the full simulation in non-visual mode.")]
//    public int NumberOfReplications = 10;
//    public float SimMaxTime = 2000f;

//    [Header("System Configuration")]
//    public SchedulingPolicy workerSchedulingPolicy = SchedulingPolicy.FirstComeFirstServed; // <-- ADD THIS LINE
//    public int BatchOrderSize = 200;
//    public int WipLimit = 20;
//    public int TotalSharedWorkers = 10;
//    public int TotalSharedTrolleys = 3;

//    [Header("Scene References (for Visual Mode)")]
//    public List<NodeVisualizer> SceneNodeVisualizers;
//    public Transform entitiesContainer;
//    public GameObject entityPrefab;

//    // --- ENSURE YOU HAVE THESE THREE LINES ---
//    public Transform workersContainer;
//    public Transform workerHomeLocation;
//    public GameObject workerPrefab;

//    // Add this enum at the top of Simulator.cs
//    public enum SchedulingPolicy
//    {
//        FirstComeFirstServed,
//        ShortestProcessingTime
//    }

//    // NEW: Dictionary to track entity visualizers
//    private readonly Dictionary<int, EntityVisualizer> _activeVisualizers = new Dictionary<int, EntityVisualizer>();

//    private readonly List<ReplicationStats> allReplicationResults = new List<ReplicationStats>();

//    void Awake()
//    {
//        if (Instance != null && Instance != this)
//        {
//            Destroy(gameObject);
//        }
//        else
//        {
//            Instance = this;
//        }
//    }


//    void Start()
//    {
//        if (EnableVisualsAndLogs)
//        {
//            Debug.Log("===== STARTING SIMULATION IN VISUAL MODE =====");
//            StartCoroutine(RunVisualReplication());
//        }
//        else
//        {
//            Debug.Log($"===== STARTING {NumberOfReplications} HEADLESS SIMULATION RUNS =====");
//            // MODIFICATION #1: Start the headless run as a coroutine
//            StartCoroutine(RunAllHeadlessReplications());
//        }
//    }

//    // In Assets/Scripts/Simulator.cs, replace your existing RunAllHeadlessReplications

//    // In Simulator.cs

//    private IEnumerator RunAllHeadlessReplications()
//    {
//        Debug.Log("Starting headless replications. The editor may be slow but should not freeze.");

//        int progressInterval = Mathf.Max(1, NumberOfReplications / 10);

//        for (int i = 0; i < NumberOfReplications; i++)
//        {
//            var simInstance = new SimulationEngine(this);
//            IEnumerator simCoroutine = simInstance.Run();

//            // --- THE FIX ---
//            // Replace the blocking `while` loop with this non-blocking version.
//            // This processes the simulation's events over multiple frames.
//            while (simCoroutine.MoveNext())
//            {
//                // If the simulation engine yielded, we also yield to Unity.
//                if (simCoroutine.Current != null)
//                {
//                    yield return simCoroutine.Current;
//                }
//            }
//            // A single replication is now complete.

//            allReplicationResults.Add(simInstance.GetResults());

//            if ((i + 1) % progressInterval == 0 && (i + 1) < NumberOfReplications)
//            {
//                simInstance.LogTagStatus();

//                GenerateIntermediateReport(i + 1);
//            }

//            // We can also yield here between replications, but the main fix is above.
//            yield return null;
//        }

//        GenerateFinalReport();
//        Debug.Log("===== ALL SIMULATION RUNS COMPLETE =====");
//    }

//    private IEnumerator RunVisualReplication()
//    {
//        var simInstance = new SimulationEngine(this);
//        yield return StartCoroutine(simInstance.Run());
//        allReplicationResults.Add(simInstance.GetResults());
//        GenerateFinalReport();
//        Debug.Log("===== VISUAL SIMULATION RUN COMPLETE =====");
//    }

//    // In Assets/Scripts/Simulator.cs, replace your existing GenerateFinalReport

//    private void GenerateFinalReport()
//    {
//        var sb = new StringBuilder();
//        sb.AppendLine($"\n\n=============== FINAL SIMULATION REPORT ({(EnableVisualsAndLogs ? "1 Visual Run" : $"{NumberOfReplications} Headless Runs")}) ================");
//        sb.AppendLine($"System Config: WIP Limit={WipLimit}, Workers={TotalSharedWorkers}, Trolleys={TotalSharedTrolleys}");
//        sb.AppendLine($"Simulation Time per Replication: {SimMaxTime} time units");
//        sb.AppendLine("----------------------------------------------------");
//        sb.AppendLine("AVERAGED SYSTEM-WIDE RESULTS:");
//        sb.AppendLine("----------------------------------------------------");

//        if (allReplicationResults.Count == 0)
//        {
//            sb.AppendLine("No results to report.");
//            Debug.Log(sb.ToString());
//            return;
//        }

//        // --- System-Wide Stats ---
//        float avgThroughput = allReplicationResults.Average(r => r.SystemThroughput);
//        float avgSojournTime = allReplicationResults.Average(r => r.AverageSojournTime);
//        float calculatedWip = avgThroughput * avgSojournTime;

//        sb.AppendLine($"Average System Throughput (X): {avgThroughput:F4} parts / time unit");
//        sb.AppendLine($"Average System Sojourn Time (W): {avgSojournTime:F2} time units");
//        sb.AppendLine($"Little's Law Check: Target L = {WipLimit}, Calculated L (X*W) = {calculatedWip:F2}");

//        // --- Node-Specific Stats and Verification ---
//        sb.AppendLine("\n----------------------------------------------------");
//        sb.AppendLine("AVERAGED NODE-SPECIFIC RESULTS & GORDON-NEWELL VERIFICATION:");
//        sb.AppendLine("----------------------------------------------------");

//        var firstResult = allReplicationResults.FirstOrDefault();
//        if (firstResult?.NodeStatistics == null)
//        {
//            sb.AppendLine("No node statistics available.");
//            Debug.Log(sb.ToString());
//            return;
//        }

//        // Create a lookup from Node ID to its mean service time from the visualizer settings
//        Dictionary<string, float> meanServiceTimes = SceneNodeVisualizers
//            .Where(viz => viz != null && viz.ProcessingTime > 0)
//            .ToDictionary(viz => viz.LogicalNodeId, viz => viz.ProcessingTime);

//        // NEW: Define routing probabilities for correct calculations
//        var routingProbabilities = new Dictionary<string, float>
//    {
//        // Nodes that ALL entities visit (probability = 1.0)
//        {"LC_Load", 1.0f},
//        {"LaserCutting_Machine", 1.0f},
//        {"LC_Unload", 1.0f},
//        {"Transport_LC", 1.0f},
//        {"CNC_Load", 1.0f},
//        {"CNCBending_Machine", 1.0f},
//        {"CNC_Unload", 1.0f},
        
//        // Power Press path (only 30% of entities visit these)
//        {"PP_Load", 0.3f},
//        {"PowerPress_Machine", 0.3f},
//        {"PP_Unload", 0.3f},
//        {"Transport_PP_to_CNC", 0.3f}
//    };

//        // Use a defined order for readable reports
//        var orderedNodeIDs = new List<string> {
//        "LC_Load",
//        "LaserCutting_Machine",
//        "LC_Unload",
//        "Transport_LC",
//        "PP_Load",
//        "PowerPress_Machine",
//        "PP_Unload",
//        "Transport_PP_to_CNC",
//        "CNC_Load",
//        "CNCBending_Machine",
//        "CNC_Unload"
//    };

//        foreach (var nodeId in orderedNodeIDs)
//        {
//            if (!firstResult.NodeStatistics.ContainsKey(nodeId)) continue;

//            // --- Get Simulated Results ---
//            float avgSimulatedUtil = allReplicationResults.Average(r => r.NodeStatistics[nodeId].Utilization);
//            float avgQueueLength = allReplicationResults.Average(r => r.NodeStatistics[nodeId].AvgQueueLength);
//            float avgTimeInQueue = allReplicationResults.Average(r => r.NodeStatistics[nodeId].AvgTimeInQueue);

//            sb.AppendLine($"[{nodeId}]");
//            sb.AppendLine($"  - Avg. Queue Length (Lq): {avgQueueLength:F3} entities");
//            sb.AppendLine($"  - Avg. Time in Queue (Wq): {avgTimeInQueue:F3} time units");

//            // --- FIXED: Gordon-Newell Verification with Routing Probabilities ---
//            if (meanServiceTimes.TryGetValue(nodeId, out float serviceTime))
//            {
//                // NEW: Get the routing probability for this node
//                float routingProb = routingProbabilities.GetValueOrDefault(nodeId, 1.0f);

//                // FIXED: Adjust expected utilization by routing probability
//                float calculatedUtil = avgThroughput * serviceTime * routingProb;

//                float difference = Math.Abs(avgSimulatedUtil - calculatedUtil) / (avgSimulatedUtil > 0 ? avgSimulatedUtil : 0.001f);

//                sb.AppendLine($"  - Avg. Server Utilization (ρ):");
//                sb.AppendLine($"    - Simulated: {avgSimulatedUtil:P2}");
//                sb.AppendLine($"    - Calculated (X*S*P): {calculatedUtil:P2}  (Difference: {difference:P1})");

//                // NEW: Show routing probability for clarity
//                if (routingProb < 1.0f)
//                {
//                    sb.AppendLine($"    - Routing Probability (P): {routingProb:P0}");
//                }
//            }
//            else
//            {
//                // For nodes without a processing time
//                sb.AppendLine($"  - Avg. Server Utilization (ρ): {avgSimulatedUtil:P2} (No service time for calculation)");
//            }
//            sb.AppendLine(); // Add a blank line for readability
//        }

//        // NEW: Add routing summary
//        sb.AppendLine("----------------------------------------------------");
//        sb.AppendLine("ROUTING SUMMARY:");
//        sb.AppendLine("----------------------------------------------------");
//        sb.AppendLine("LC → Transport_LC → 30% PP_Load → PowerPress → PP_Unload → Transport_PP_to_CNC → CNC");
//        sb.AppendLine("                 → 70% CNC_Load → CNCBending → CNC_Unload");
//        sb.AppendLine("====================================================\n");

//        Debug.Log(sb.ToString());
//    }

//    // --- VISUAL-ONLY METHODS ---
//    public void InstantiateEntityVisual(Entity entity, SimulationEngine simEngine)
//    {
//        if (!EnableVisualsAndLogs || entityPrefab == null) return;

//        GameObject entityGO = Instantiate(entityPrefab, entitiesContainer);
//        EntityVisualizer viz = entityGO.GetComponent<EntityVisualizer>();
//        if (viz != null)
//        {
//            viz.Initialize(entity, simEngine);
//            // UPDATED: Add the new visualizer to the dictionary
//            _activeVisualizers[entity.Id] = viz;
//        }
//    }

//    public void InstantiateWorkerVisual(Worker worker, SimulationEngine simEngine)
//    {
//        if (!EnableVisualsAndLogs || workerPrefab == null) return;

//        GameObject workerGO = Instantiate(workerPrefab, workerHomeLocation.position, Quaternion.identity, workersContainer);
//        workerGO.name = $"WorkerVisual_{worker.Id}";

//        WorkerVisualizer viz = workerGO.GetComponent<WorkerVisualizer>();
//        if (viz != null)
//        {
//            // This is the crucial link between the data and the visual
//            viz.Initialize(worker, simEngine);
//        }
//    }

//    // NEW: Public method to update a specific entity's target
//    public void UpdateEntityVisualTarget(int entityId, Vector3 targetPosition, Color targetColor)
//    {
//        if (!EnableVisualsAndLogs) return;

//        if (_activeVisualizers.TryGetValue(entityId, out EntityVisualizer viz))
//        {
//            viz.SetTarget(targetPosition, targetColor);
//        }
//    }



//    public void DestroyEntityVisual(int entityId)
//    {
//        if (!EnableVisualsAndLogs) return;

//        // UPDATED: Find the visualizer in the dictionary and destroy it
//        if (_activeVisualizers.TryGetValue(entityId, out EntityVisualizer viz))
//        {
//            _activeVisualizers.Remove(entityId);
//            Destroy(viz.gameObject);
//        }
//    }

//    // In Assets/Scripts/Simulator.cs, add this new method

//    private void GenerateIntermediateReport(int completedReplications)
//    {
//        var sb = new StringBuilder();
//        sb.AppendLine($"\n--- INTERMEDIATE REPORT: {completedReplications}/{NumberOfReplications} Replications Complete ---");

//        if (allReplicationResults.Count == 0) return;

//        float avgThroughput = allReplicationResults.Average(r => r.SystemThroughput);
//        float avgSojournTime = allReplicationResults.Average(r => r.AverageSojournTime);

//        sb.AppendLine($"--> Current Avg Throughput: {avgThroughput:F4}");
//        sb.AppendLine($"--> Current Avg Sojourn Time: {avgSojournTime:F2}");

//        Debug.Log(sb.ToString());
//    }
//}

///// <summary>
///// This is the "Engine" class. It is NOT a MonoBehaviour.
///// Renamed from SimulationInstance to SimulationEngine to avoid conflicts.
///// </summary>
//public class SimulationEngine
//{
//    public float CurrentTime { get; private set; }
//    private readonly List<Event> eventQueue = new List<Event>();
//    public readonly Dictionary<string, BaseNode> nodes = new Dictionary<string, BaseNode>();
//    //private readonly List<Task> OpenTasks = new List<Task>();
//    private readonly Dictionary<string, NodeVisualizer> nodeVisualizers = new Dictionary<string, NodeVisualizer>();
//    public WorkerPool WorkerPool { get; private set; }
//    public TrolleyPool TrolleyPool { get; private set; }
//    public Simulator config;
//    public Transform workerHomeLocation { get; private set; }

//    // --- NEW: Task Management ---
//    //private readonly Queue<Task> _pendingTasks = new Queue<Task>();
//    private readonly List<Task> _pendingTasks = new List<Task>();
//    private readonly SchedulingPolicy _schedulingPolicy; // <-- 1. ADD THIS FIELD
//    public SimulationEngine(Simulator simulator)
//    {
//        this.config = simulator;
//        // --- ADD THIS LINE ---
//        // This passes the choice from the Inspector into the simulation engine
//        this._schedulingPolicy = simulator.workerSchedulingPolicy;
//        Entity.ResetCounter();
//        Task.ResetCounter();
//    }

//    public IEnumerator Run()
//    {
//        InitializeModel();
//        // Add a counter for the headless mode yield
//        int eventCounter = 0;

//        while (eventQueue.Count > 0)
//        {
//            Event currentEvent = GetNextEventFromQueue();
//            if (currentEvent == null || currentEvent.Time > config.SimMaxTime)
//            {
//                CurrentTime = config.SimMaxTime;
//                break;
//            }

//            if (config.EnableVisualsAndLogs && currentEvent.Time > CurrentTime)
//            {
//                yield return new WaitForSeconds(config.EventDelay);
//            }

//            CurrentTime = currentEvent.Time;

//            if (nodes.TryGetValue(currentEvent.NodeId, out BaseNode targetNode))
//            {
//                switch (currentEvent.EventType)
//                {
//                    case "ARRIVAL": targetNode.HandleArrival(currentEvent.EntityRef, CurrentTime); break;
//                    case "LOAD_COMPLETE": if (targetNode is LoadNode ln) ln.HandleLoadComplete(currentEvent.EntityRef, CurrentTime, currentEvent.Details); break;
//                    case "UNLOAD_COMPLETE": if (targetNode is UnloadNode un) un.HandleUnloadComplete(currentEvent.EntityRef, CurrentTime, currentEvent.Details); break;
//                    case "PROCESS_COMPLETE": if (targetNode is ProcessNode qn) qn.HandleProcessComplete(currentEvent.EntityRef, CurrentTime, currentEvent.Details); break;
//                    case "TRANSPORT_COMPLETE": if (targetNode is TransportNode tn) tn.HandleTransportComplete(currentEvent.EntityRef, CurrentTime, currentEvent.Details); break;
//                }
//                AssignAvailableTasks();

//                //LogTagStatus();
//            }

//            if (config.EnableVisualsAndLogs)
//            {
//                // Yield every event for smooth visuals
//                yield return null;
//            }
//            else
//            {
//                // In headless mode, only yield every 1000 events to keep it fast but responsive.
//                eventCounter++;
//                //if (eventCounter > 50000000)
//                //{
//                //    yield return null;
//                //    eventCounter = 0;
//                //}
//            }
//        }
//    }

//    public ReplicationStats GetResults()
//    {
//        var results = new ReplicationStats { NodeStatistics = new Dictionary<string, NodeStats>() };
//        if (nodes.TryGetValue("Sink", out BaseNode sinkNode) && sinkNode is SinkNode sink)
//        {
//            results.SystemThroughput = sink.TotalCompleted > 0 ? sink.TotalCompleted / CurrentTime : 0;
//            results.AverageSojournTime = sink.sojournTimes.Any() ? sink.sojournTimes.Average() : 0;
//        }
//        foreach (var node in nodes.Values)
//        {
//            if (node.NodeId != "Start" && node.NodeId != "Sink")
//            {
//                results.NodeStatistics[node.NodeId] = node.GetFinalStats(CurrentTime);
//            }
//        }
//        return results;
//    }

//    // In the SimulationEngine class (inside Simulator.cs)

//    private void InitializeModel()
//    {
//        // --- STEP 1: Create all the logical simulation nodes first. ---
//        // This populates the `nodes` dictionary with all our stations.
//        CreateCONWIPNodes();

//        // --- STEP 2: Initialize the resource pools ---
//        this.WorkerPool = new WorkerPool(config.TotalSharedWorkers, this);
//        this.TrolleyPool = new TrolleyPool(config.TotalSharedTrolleys, this);
//        this.workerHomeLocation = config.workerHomeLocation;

//        // --- STEP 3: Link the Visuals to the Logic ---
//        if (config.EnableVisualsAndLogs)
//        {
//            // Loop through each NodeVisualizer from the Inspector
//            foreach (var visualizer in config.SceneNodeVisualizers)
//            {
//                if (visualizer == null || string.IsNullOrEmpty(visualizer.LogicalNodeId)) continue;

//                // Add the visualizer to our lookup dictionary for later use
//                this.nodeVisualizers[visualizer.LogicalNodeId] = visualizer;

//                // Now, find the matching logical node that we already created in Step 1
//                if (nodes.TryGetValue(visualizer.LogicalNodeId, out BaseNode logicalNode))
//                {
//                    // **This is the crucial link.**
//                    // It calls the Initialize method on your NodeVisualizer script.
//                    visualizer.Initialize(logicalNode);
//                }
//                else
//                {
//                    Debug.LogWarning($"Could not find logical node for visualizer with ID: {visualizer.LogicalNodeId}");
//                }
//            }
//        }

//        // --- STEP 4: Initialize worker visuals (this part is fine) ---
//        InitializeWorkerVisuals();

//        // --- STEP 5: Start the simulation ---
//        foreach (var node in nodes.Values) { node.Start(); }
//    }

//    // THE NEW, CORRECTED METHOD IN SimulationEngine
//    private void InitializeWorkerVisuals()
//    {
//        if (!config.EnableVisualsAndLogs) return;

//        // Loop through the logical workers
//        foreach (Worker worker in WorkerPool.GetAllWorkers())
//        {
//            // Tell the Simulator (which is a MonoBehaviour) to handle the instantiation
//            config.InstantiateWorkerVisual(worker, this);
//        }
//    }



//    // In SimulationEngine class (inside Simulator.cs)

//    // Replace your existing CreateCONWIPNodes method with this - NO DECISION NODES

//    void CreateCONWIPNodes()
//    {
//        var visualizerData = config.SceneNodeVisualizers.ToDictionary(v => v.LogicalNodeId);

//        float GetTime(string nodeId)
//        {
//            return visualizerData.TryGetValue(nodeId, out var viz) ? viz.ProcessingTime : -1f;
//        }

//        // === SOURCE NODE ===
//        var sourceNode = new SourceNode
//        {
//            NodeId = "Start",
//            nextNodeId = "LC_Load",
//            BatchOrderSize = config.BatchOrderSize,
//            WipLimit = config.WipLimit,
//            UseBatchMode = true
//        };
//        sourceNode.Initialize(this); AddNode(sourceNode);

//        // === LASER CUTTING STATION ===
//        var lcLoad = new LoadNode { NodeId = "LC_Load", nextNodeId = "LaserCutting_Machine" };
//        float t1 = GetTime(lcLoad.NodeId);
//        if (t1 > 0) lcLoad.LoadingTimeSampler = Samplers.ExponentialSampler(1.0f / t1);
//        lcLoad.Initialize(this); AddNode(lcLoad);

//        var laserCutting = new ProcessNode { NodeId = "LaserCutting_Machine", nextNodeId = "LC_Unload" };
//        float t2 = GetTime(laserCutting.NodeId);
//        if (t2 > 0) laserCutting.ProcessingTimeSampler = Samplers.ExponentialSampler(1.0f / t2);
//        laserCutting.Initialize(this); AddNode(laserCutting);

//        var lcUnload = new UnloadNode { NodeId = "LC_Unload", nextNodeId = "Transport_LC" };
//        float t3 = GetTime(lcUnload.NodeId);
//        if (t3 > 0) lcUnload.UnloadingTimeSampler = Samplers.ExponentialSampler(1.0f / t3);
//        lcUnload.Initialize(this); AddNode(lcUnload);

//        // === TRANSPORT WITH PROBABILISTIC ROUTING (no specific machine name) ===
//        var transport = new TransportNode { NodeId = "Transport_LC" }; // Generic name since it routes to multiple destinations
//        float t4 = GetTime(transport.NodeId);
//        if (t4 > 0) transport.TravelTimeSampler = Samplers.ExponentialSampler(1.0f / t4);
//        // Add probabilistic routing
//        transport.routingDestinations.Add(new RoutingDestination("PP_Load", 0.3f));      // 70% to Power Press
//        transport.routingDestinations.Add(new RoutingDestination("CNC_Load", 0.7f));     // 30% to CNC Bending
//        transport.Initialize(this); AddNode(transport);

//        // === POWER PRESS STATION ===
//        var ppLoad = new LoadNode { NodeId = "PP_Load", nextNodeId = "PowerPress_Machine" };
//        float t5 = GetTime(ppLoad.NodeId);
//        if (t5 > 0) ppLoad.LoadingTimeSampler = Samplers.ExponentialSampler(1.0f / t5);
//        ppLoad.Initialize(this); AddNode(ppLoad);

//        var powerPress = new ProcessNode { NodeId = "PowerPress_Machine", nextNodeId = "PP_Unload" };
//        float t6 = GetTime(powerPress.NodeId);
//        if (t6 > 0) powerPress.ProcessingTimeSampler = Samplers.ExponentialSampler(1.0f / t6);
//        powerPress.Initialize(this); AddNode(powerPress);

//        var ppUnload = new UnloadNode { NodeId = "PP_Unload", nextNodeId = "Transport_PP_to_CNC" };
//        float t7 = GetTime(ppUnload.NodeId);
//        if (t7 > 0) ppUnload.UnloadingTimeSampler = Samplers.ExponentialSampler(1.0f / t7);
//        ppUnload.Initialize(this); AddNode(ppUnload);

//        // === TRANSPORT: PP to CNC (compulsory, specific destination) ===
//        var transportPPToCNC = new TransportNode { NodeId = "Transport_PP_to_CNC", nextNodeId = "CNC_Load" };
//        float t8 = GetTime(transportPPToCNC.NodeId);
//        if (t8 > 0) transportPPToCNC.TravelTimeSampler = Samplers.ExponentialSampler(1.0f / t8);
//        transportPPToCNC.Initialize(this); AddNode(transportPPToCNC);

//        // === CNC BENDING STATION ===
//        var cncLoad = new LoadNode { NodeId = "CNC_Load", nextNodeId = "CNCBending_Machine" };
//        float t9 = GetTime(cncLoad.NodeId);
//        if (t9 > 0) cncLoad.LoadingTimeSampler = Samplers.ExponentialSampler(1.0f / t9);
//        cncLoad.Initialize(this); AddNode(cncLoad);

//        var cncBending = new ProcessNode { NodeId = "CNCBending_Machine", nextNodeId = "CNC_Unload" };
//        float t10 = GetTime(cncBending.NodeId);
//        if (t10 > 0) cncBending.ProcessingTimeSampler = Samplers.ExponentialSampler(1.0f / t10);
//        cncBending.Initialize(this); AddNode(cncBending);

//        var cncUnload = new UnloadNode { NodeId = "CNC_Unload", nextNodeId = "Sink" };
//        float t11 = GetTime(cncUnload.NodeId);
//        if (t11 > 0) cncUnload.UnloadingTimeSampler = Samplers.ExponentialSampler(1.0f / t11);
//        cncUnload.Initialize(this); AddNode(cncUnload);

//        // === SINK NODE ===
//        var sinkNode = new SinkNode { NodeId = "Sink", SourceNodeId = "Start" };
//        sinkNode.Initialize(this); AddNode(sinkNode);
//    }

//    public void ScheduleEvent(Event newEvent)
//    {
//        if (newEvent.Time < this.CurrentTime) newEvent.Time = this.CurrentTime;
//        int i = 0;
//        while (i < eventQueue.Count && eventQueue[i].CompareTo(newEvent) <= 0) i++;
//        eventQueue.Insert(i, newEvent);
//    }

//    private Event GetNextEventFromQueue()
//    {
//        if (eventQueue.Count == 0) return null;
//        Event nextEvent = eventQueue[0];
//        eventQueue.RemoveAt(0);
//        return nextEvent;
//    }

//    public void AddNode(BaseNode node) => nodes[node.NodeId] = node;
//    public BaseNode GetNodeById(string nodeId) => nodes.TryGetValue(nodeId, out var node) ? node : null;
//    public NodeVisualizer GetNodeVisualizer(string nodeId) => nodeVisualizers.TryGetValue(nodeId, out var viz) ? viz : null;
//    /// <summary>
//    /// Called by nodes when they need a worker for a task.
//    /// </summary>
//    public void RequestTask(Task task)
//    {
//        //_pendingTasks.Enqueue(task);
//        _pendingTasks.Add(task);
//        Debug.Log($"[Time: {CurrentTime:F2}] SimulationEngine: Node {task.LocationNode.NodeId} requested a task for Entity {task.TargetEntity.Id}. Pending tasks: {_pendingTasks.Count}");
//        AssignAvailableTasks(); // Immediately try to assign
//    }

//    // In the SimulationEngine class (inside Simulator.cs)

//    public void AssignAvailableTasks()
//    {
//        List<Worker> idleWorkers = WorkerPool.GetIdleWorkers();

//        // --- LOGIC SWITCH ---
//        // If the policy is SPT, sort the list by duration.
//        // Otherwise, for FCFS, we do nothing and process the list in its natural arrival order.
//        if (_schedulingPolicy == SchedulingPolicy.ShortestProcessingTime)
//        {
//            _pendingTasks.Sort((a, b) => a.Duration.CompareTo(b.Duration));
//        }

//        // --- UPDATED DEBUGGING CODE ---
//        // This log will now work for either policy.
//        if (_pendingTasks.Count > 1 && idleWorkers.Count > 0)
//        {
//            var sb = new System.Text.StringBuilder();

//            // Dynamically change the title based on the selected policy
//            sb.AppendLine($"--- [Time: {CurrentTime:F2}] {_schedulingPolicy} PRE-ASSIGNMENT CHECK ---");
//            sb.AppendLine($"An idle worker is choosing from {_pendingTasks.Count} waiting tasks:");

//            // This loop will show the sorted list for SPT, or the arrival order for FCFS
//            foreach (var task in _pendingTasks)
//            {
//                sb.AppendLine($"  -> Task at '{task.LocationNode.NodeId}' (Type: {task.TaskType}) | DURATION: {task.Duration:F2}");
//            }

//            // Dynamically change the explanation text
//            string explanation = _schedulingPolicy == SchedulingPolicy.ShortestProcessingTime
//                ? "(the shortest)."
//                : "(the first to arrive).";
//            sb.AppendLine($"--> Worker will select the first task in this list {explanation}");

//            Debug.Log(sb.ToString());
//        }
//        // --- END OF DEBUGGING CODE ---

//        // The rest of the assignment logic remains the same
//        while (_pendingTasks.Count > 0 && idleWorkers.Count > 0)
//        {
//            Worker worker = idleWorkers[0];
//            idleWorkers.RemoveAt(0);

//            Task assignedTask = _pendingTasks[0];
//            _pendingTasks.RemoveAt(0);

//            worker.AssignTask(assignedTask, CurrentTime);
//            assignedTask.LocationNode.OnWorkerAssigned(assignedTask.TargetEntity, worker, CurrentTime);
//        }
//    }

//    public void LogAnimationEvent(string eventName, int? entityId = null, string nodeId = null, string toNodeId = null)
//    {
//        if (config.EnableVisualsAndLogs)
//        {
//            string logMessage = $"[Time: {CurrentTime:F2}] {eventName} | Entity: {entityId?.ToString() ?? "N/A"} | Node: {nodeId ?? "N/A"}";
//            if (!string.IsNullOrEmpty(toNodeId)) { logMessage += $" -> {toNodeId}"; }
//            Debug.Log(logMessage);
//        }
//    }

//    public Vector3? GetNodePosition(string nodeId)
//    {
//        NodeVisualizer viz = GetNodeVisualizer(nodeId);
//        return viz?.transform.position;
//    }

//    public void InstantiateEntityVisual(Entity entity)
//    {
//        config.InstantiateEntityVisual(entity, this);
//    }

//    public void DestroyEntityVisual(int entityId)
//    {
//        config.DestroyEntityVisual(entityId);
//    }

//    public bool TryGetNodeVisualizer(string nodeId, out NodeVisualizer visualizer)
//    {
//        return nodeVisualizers.TryGetValue(nodeId, out visualizer);
//    }

//    public void SetWorkerHomeLocation(Transform homeLocation)
//    {
//        workerHomeLocation = homeLocation;
//    }

//    // NEW: A helper method for nodes to call to update visuals
//    // ADD THIS ENTIRE METHOD TO SimulationEngine.cs

//    public void UpdateEntityVisuals(Entity entity, string nodeId, int position)
//    {
//        // Make sure we are in visual mode
//        if (!config.EnableVisualsAndLogs) return;

//        // Find the visualizer for the node
//        if (TryGetNodeVisualizer(nodeId, out NodeVisualizer nodeViz))
//        {
//            // Ask the node visualizer to calculate the physical world position
//            Vector3 targetPosition = nodeViz.GetPositionForEntity(position);

//            // Determine color based on whether the entity is in service or in queue
//            Color targetColor = position < 0 ? Color.green : Color.yellow;

//            // Call the Simulator's method to update the actual GameObject
//            config.UpdateEntityVisualTarget(entity.Id, targetPosition, targetColor);
//        }
//    }

//    // In SimulationEngine.cs, at bottom of class
//    public void LogTagStatus()
//    {
//        var sb = new System.Text.StringBuilder($"[Time {CurrentTime:F2}] Tag Status:");
//        foreach (var node in nodes.Values)
//        {
//            // use CurrentQueueSize and CurrentServerLoad
//            sb.Append($" {node.NodeId}(Q={node.CurrentQueueSize}, S={node.CurrentServerLoad});");
//        }
//        UnityEngine.Debug.Log(sb.ToString());
//    }
//}