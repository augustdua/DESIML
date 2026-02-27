# DESIML — Multi-Agent Reinforcement Learning for Manufacturing Dispatch Optimization

A discrete-event simulation (DES) of a multi-station manufacturing factory coupled with multi-agent reinforcement learning (MARL) for dynamic task dispatching. Built in Unity (C#) with Unity ML-Agents for PPO training.

## Overview

The system models a realistic manufacturing floor with multiple processing stations and shared resources. RL agents learn to dispatch tasks to workers in a way that minimizes sojourn time and maximizes throughput — outperforming classical scheduling heuristics.

### Factory Layout

```
Source → LC_Load → LaserCutting → LC_Unload → Transport_LC ─┬→ CNC_Load → CNC_Bending → CNC_Unload ─┐
                                                             │                                         │
                                                             └→ PP_Load → PowerPress → PP_Unload ──────┘
                                                                                                       │
                                                             WeldingStation (Merge) ← ─────────────────┘
                                                                      │
                                                                    Sink
```

Parts follow different routes depending on type. `SimplePart` is split into `LeftComponent` + `RightComponent` (fork), which are later merged into a `FinalProduct` at the welding station (join).

## Architecture

### 1. Discrete-Event Simulation Engine

- **Event-driven core** with a priority queue (heap-based) scheduler
- **Node types**: `SourceNode`, `ProcessNode`, `TransportNode`, `LoadNode`, `UnloadNode`, `SplitNode` (fork), `MergeNode` (join with BOM assembly), `SinkNode`
- **Multiple entity types** with configurable routing plans and service-time multipliers
- **Shared worker pool** with configurable scheduling policies (FCFS, SPT, RL)
- **Stochastic service times**: Exponential, Normal, Weibull, and Uniform samplers (inverse-transform method)
- **Batch and exponential arrival modes**

### 2. Multi-Agent RL System

- **DispatcherAgent** (global): Observes idle worker count, top-10 pending tasks (duration, type, location, wait time), and total queue length. Outputs a discrete action selecting which task to execute. Trained with PPO via Unity ML-Agents.
- **MachineAgent** (per-node): Local agents that observe individual node state and communicate with a Python RL backend via REST API for queue-ordering decisions.
- **RLManager**: Central coordinator handling multi-agent episode lifecycle, team reward distribution, and deadlock detection.

### 3. Reward Design

| Signal | Value | Purpose |
|---|---|---|
| Bottleneck relief | +0.5 | Selected task from most congested queue |
| Entity throughput | +5.0 | Per completed entity at sink |
| Final product team reward | +20.0 | Distributed to all agents on assembly completion |
| Invalid action | -0.05 | Action index out of range |
| Time pressure | -0.001 | Per decision step |
| Deadlock penalty | -1.0 | Simulation deadlocked |

### 4. Queueing Theory Validation

Python scripts implementing **Mean Value Analysis (MVA)** for closed queueing networks to validate simulation throughput and sojourn times against analytical results. Includes a bulk-service experiment for batch processing stations.

## Key Files

```
Assets/Scripts/
├── Simulator.cs              # Main simulation config and replication runner
├── DispatcherAgent.cs         # Global PPO dispatcher agent (Unity ML-Agents)
├── MachineAgent.cs            # Per-machine RL agent with Python backend
├── RLManager.cs               # Multi-agent coordinator and team rewards
├── PythonCommunicator.cs      # Unity ↔ Python REST bridge
├── BaseNode.cs                # Abstract node with queue disciplines (Priority, RR, FCFS, RL)
├── ProcessNode.cs             # Processing station
├── MergeNode.cs               # Fork-join merge with BOM assembly
├── SplitNode.cs               # Entity splitting (one-to-many)
├── TransportNode.cs           # Transport between stations
├── WorkerPool.cs / Worker.cs  # Shared worker resource management
├── Entity.cs / EntityType.cs  # Entity model with process plans
├── ManufacturingPartTypes.cs  # Part type configs (routes, arrival rates, priorities)
├── Sampler.cs                 # Stochastic distribution samplers
└── Event.cs / Task.cs         # Event and task data models

BulkServiceExperiment/
├── simulation.py              # DES for bulk-service queueing validation
└── mva.py                     # Mean Value Analysis for closed networks

analyze_logs.py                # Post-training strategy analysis (SPT vs FCFS vs learned)
config.yaml                    # ML-Agents PPO hyperparameters (Brain)
dispatcher_config.yaml         # Dispatcher-specific PPO config
```

## Training

Training uses [Unity ML-Agents](https://github.com/Unity-Technologies/ml-agents) with PPO:

```yaml
trainer_type: ppo
hyperparameters:
  batch_size: 1024
  buffer_size: 10240
  learning_rate: 0.0003
  beta: 0.005
  epsilon: 0.2
  lambd: 0.95
network_settings:
  hidden_units: 128
  num_layers: 2
max_steps: 500000
```

## Analysis

`analyze_logs.py` parses decision logs to compare the RL agent's learned policy against classical baselines:
- **Shortest Processing Time (SPT)**: Always pick the shortest task
- **First Come First Served (FCFS)**: Always pick the longest-waiting task

The script produces strategy breakdown charts showing what percentage of the agent's decisions align with each heuristic and a performance comparison.

## Tech Stack

- **Simulation & RL**: Unity 2022+, C#, Unity ML-Agents (PPO)
- **Python backend**: Flask (for MachineAgent communication), NumPy, Pandas, Matplotlib
- **Queueing theory**: Custom MVA implementation, heap-based DES

## License

MIT
