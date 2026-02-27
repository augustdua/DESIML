import heapq
import random
from collections import deque

# --- Simulation Parameters ---
WIP = 10                 # Total number of parts in the system
SIMULATION_TIME = 5000   # How long to run the simulation

# Station 1: Bulk Service
BATCH_SIZE = 4
OVEN_SERVICE_TIME = 8.0

# Station 2: Single Server
DRILL_SERVICE_TIME = 1.0

def run_simulation():
    """Runs a detailed discrete-event simulation of the 2-node factory."""
    
    event_queue = [(0.0, "PART_ARRIVAL_OVEN", part_id) for part_id in range(WIP)]
    heapq.heapify(event_queue)
    
    current_time = 0.0
    
    # State variables for the nodes
    oven_queue = deque()
    oven_busy = False
    drill_queue = deque()
    drill_busy = False
    
    # For statistics
    parts_completed = 0
    total_sojourn_time = 0
    part_entry_times = {part_id: 0.0 for part_id in range(WIP)}

    def try_start_oven_batch(time):
        nonlocal oven_busy
        if not oven_busy and len(oven_queue) >= BATCH_SIZE:
            oven_busy = True
            batch_to_process = [oven_queue.popleft() for _ in range(BATCH_SIZE)]
            # Schedule a single completion event for the entire batch
            heapq.heappush(event_queue, (time + OVEN_SERVICE_TIME, "OVEN_PROCESS_FINISH", batch_to_process))

    while current_time < SIMULATION_TIME:
        if not event_queue:
            break
            
        time, event_type, data = heapq.heappop(event_queue)
        current_time = time
        
        if event_type == "PART_ARRIVAL_OVEN":
            part_id = data
            oven_queue.append(part_id)
            try_start_oven_batch(current_time)

        elif event_type == "OVEN_PROCESS_FINISH":
            oven_busy = False
            processed_batch = data
            for part_id in processed_batch:
                # Send all parts from the finished batch to the drill
                heapq.heappush(event_queue, (current_time, "PART_ARRIVAL_DRILL", part_id))
            try_start_oven_batch(current_time) # Check if a new batch can start now

        elif event_type == "PART_ARRIVAL_DRILL":
            part_id = data
            if not drill_busy:
                drill_busy = True
                heapq.heappush(event_queue, (current_time + DRILL_SERVICE_TIME, "DRILL_PROCESS_FINISH", part_id))
            else:
                drill_queue.append(part_id)

        elif event_type == "DRILL_PROCESS_FINISH":
            finished_part_id = data
            
            # Record statistics for this completed cycle
            parts_completed += 1
            sojourn = current_time - part_entry_times[finished_part_id]
            total_sojourn_time += sojourn
            
            # Part cycles back to the oven queue, and we reset its timer
            part_entry_times[finished_part_id] = current_time
            heapq.heappush(event_queue, (current_time, "PART_ARRIVAL_OVEN", finished_part_id))
            
            if drill_queue:
                next_part_id = drill_queue.popleft()
                heapq.heappush(event_queue, (current_time + DRILL_SERVICE_TIME, "DRILL_PROCESS_FINISH", next_part_id))
            else:
                drill_busy = False

    # --- Final Results ---
    throughput = parts_completed / current_time if current_time > 0 else 0
    avg_sojourn_time = total_sojourn_time / parts_completed if parts_completed > 0 else 0
    
    return throughput, avg_sojourn_time