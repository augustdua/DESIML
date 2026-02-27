import heapq
from collections import deque

# --- Verification Parameters ---
WIP = 10

# Effective service time for the oven when processing one part at a time
OVEN_STATION_SERVICE_TIME = 2.0  # 8 minutes / 4 parts in a batch
DRILL_STATION_SERVICE_TIME = 1.0

SIMULATION_TIME = 5000

def run_simple_simulation():
    """Simulates the simplified 2-node system with only single servers."""
    
    event_queue = [(0.0, "PART_ARRIVAL_OVEN", part_id) for part_id in range(WIP)]
    heapq.heapify(event_queue)
    
    current_time = 0.0
    
    # State variables for the nodes
    oven_queue = deque()
    oven_busy = False
    drill_queue = deque()
    drill_busy = False
    
    # Statistics
    parts_completed_cycle = 0
    total_sojourn_time = 0
    part_entry_times = {part_id: 0.0 for part_id in range(WIP)}

    while current_time < SIMULATION_TIME:
        if not event_queue:
            break
            
        time, event_type, data = heapq.heappop(event_queue)
        current_time = time
        
        if event_type == "PART_ARRIVAL_OVEN":
            part_id = data
            if not oven_busy:
                oven_busy = True
                heapq.heappush(event_queue, (current_time + OVEN_STATION_SERVICE_TIME, "OVEN_FINISH", part_id))
            else:
                oven_queue.append(part_id)

        elif event_type == "OVEN_FINISH":
            finished_part_id = data
            heapq.heappush(event_queue, (current_time, "PART_ARRIVAL_DRILL", finished_part_id))
            if oven_queue:
                next_part = oven_queue.popleft()
                heapq.heappush(event_queue, (current_time + OVEN_STATION_SERVICE_TIME, "OVEN_FINISH", next_part))
            else:
                oven_busy = False

        elif event_type == "PART_ARRIVAL_DRILL":
            part_id = data
            if not drill_busy:
                drill_busy = True
                heapq.heappush(event_queue, (current_time + DRILL_STATION_SERVICE_TIME, "DRILL_FINISH", part_id))
            else:
                drill_queue.append(part_id)

        elif event_type == "DRILL_FINISH":
            finished_part_id = data
            parts_completed_cycle += 1
            sojourn = current_time - part_entry_times[finished_part_id]
            total_sojourn_time += sojourn
            
            part_entry_times[finished_part_id] = current_time
            heapq.heappush(event_queue, (current_time, "PART_ARRIVAL_OVEN", finished_part_id))
            
            if drill_queue:
                next_part = drill_queue.popleft()
                heapq.heappush(event_queue, (current_time + DRILL_STATION_SERVICE_TIME, "DRILL_FINISH", next_part))
            else:
                drill_busy = False

    throughput = parts_completed_cycle / current_time if current_time > 0 else 0
    avg_sojourn_time = total_sojourn_time / parts_completed_cycle if parts_completed_cycle > 0 else 0
    
    return throughput, avg_sojourn_time

def run_simple_mva(wip_level):
    """Runs a standard, exact MVA for a simple 2-node, single-server system."""
    
    stations = [
        {'name': "Oven_Station", 'S': OVEN_STATION_SERVICE_TIME},
        {'name': "Drill_Station", 'S': DRILL_STATION_SERVICE_TIME}
    ]
    
    queue_lengths = {s['name']: 0.0 for s in stations}
    
    for n in range(1, wip_level + 1):
        sojourn_times = {s['name']: s['S'] * (1 + queue_lengths[s['name']]) for s in stations}
        total_sojourn_time = sum(sojourn_times.values())
        system_throughput = n / total_sojourn_time if total_sojourn_time > 0 else 0
        
        for s in stations:
            queue_lengths[s['name']] = system_throughput * sojourn_times[s['name']]
            
    return system_throughput, total_sojourn_time

# --- Main Execution ---
if __name__ == "__main__":
    print("--- Verification for Simple 2-Node System ---")
    print(f"Parameters: WIP = {WIP}, Oven S = {OVEN_STATION_SERVICE_TIME}, Drill S = {DRILL_STATION_SERVICE_TIME}")
    print("-" * 50)
    
    sim_throughput, sim_sojourn = run_simple_simulation()
    print("[Simplified Simulation Result]")
    print(f"  Throughput:       {sim_throughput:.4f} parts/minute")
    print(f"  Avg Sojourn Time: {sim_sojourn:.2f} minutes\n")
    
    mva_throughput, mva_sojourn = run_simple_mva(WIP)
    print("[Standard MVA Result]")
    print(f"  Throughput:       {mva_throughput:.4f} parts/minute")
    print(f"  Avg Sojourn Time: {mva_sojourn:.2f} minutes")
    print("-" * 50)