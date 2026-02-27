import pandas as pd
import matplotlib.pyplot as plt
import re
import os

# --- Configuration ---
LOG_FILENAME = 'full_decision_log.csv'

# --- Data Parsing Functions ---

def parse_line_manually(line):
    """Manually parses a single line of the potentially malformed CSV."""
    try:
        parts = line.rsplit(',"', 1)
        main_data_str = parts[0]
        obs_vector_str = parts[1].rstrip('"\n')
        main_data_list = main_data_str.split(',')
        
        sim_time = float(main_data_list[0])
        action_index = int(main_data_list[1])
        chosen_task_str = main_data_list[2]
        full_menu_str = ",".join(main_data_list[3:])
        
        return [sim_time, action_index, chosen_task_str, full_menu_str]
    except (IndexError, ValueError):
        return None

def get_task_type_from_loc(loc_str):
    """Infers the task type from the location string."""
    if not isinstance(loc_str, str): return "UNKNOWN"
    if "load" in loc_str.lower(): return "LOAD"
    if "unload" in loc_str.lower(): return "UNLOAD"
    if "transport" in loc_str.lower(): return "TRANSPORT"
    if "machine" in loc_str.lower(): return "PROCESS"
    return "UNKNOWN"

def parse_task_string(task_str):
    """Extracts Loc, Dur, Wait, and Type from a single task string."""
    loc_match = re.search(r'Loc:([^,]+)', task_str)
    dur_match = re.search(r'Dur:([\d\.]+)', task_str)
    wait_match = re.search(r'Wait:([\d\.]+)', task_str)
    loc = loc_match.group(1) if loc_match else "N/A"
    return {
        'loc': loc,
        'dur': float(dur_match.group(1)) if dur_match else 0,
        'wait': float(wait_match.group(1)) if wait_match else 0,
        'type': get_task_type_from_loc(loc)
    }

def get_fcfs_index(menu_str):
    """Finds the index of the FCFS task in the task menu."""
    if not isinstance(menu_str, str) or not menu_str: return -1
    tasks = [parse_task_string(s) for s in menu_str.split(';') if s]
    if not tasks: return -1
    fcfs_task = max(tasks, key=lambda x: x['wait'])
    for i, task in enumerate(tasks):
        if task['loc'] == fcfs_task['loc'] and task['dur'] == fcfs_task['dur'] and task['wait'] == fcfs_task['wait']:
            return i
    return -1

# --- Main Analysis Function ---

def analyze_agent_logs(filename):
    if not os.path.exists(filename):
        print(f"--- ERROR: File not found: '{filename}' ---")
        return

    parsed_data = []
    with open(filename, 'r', encoding='utf-8') as f:
        header = f.readline()
        for line in f:
            if line.strip():
                parsed_line = parse_line_manually(line)
                if parsed_line:
                    parsed_data.append(parsed_line)

    if not parsed_data:
        print("--- ERROR: No valid data could be parsed from the log file. ---")
        return
        
    df = pd.DataFrame(parsed_data, columns=["SimTime", "ChosenActionIndex", "ChosenTask_Details", "Full_Task_Menu"])

    # --- Feature Extraction for ALL rows ---
    df['ChosenTaskParsed'] = df['ChosenTask_Details'].apply(parse_task_string)
    df['ChosenDuration'] = df['ChosenTaskParsed'].apply(lambda x: x['dur'])
    df['ChosenWaitTime'] = df['ChosenTaskParsed'].apply(lambda x: x['wait'])
    df['FcfsIndex'] = df['Full_Task_Menu'].apply(get_fcfs_index)
    
    def categorize_strategy(row):
        is_spt = row['ChosenActionIndex'] == 0
        is_fcfs = row['ChosenActionIndex'] == row['FcfsIndex']
        if is_spt and is_fcfs: return 'Both (SPT & FCFS)'
        elif is_spt: return 'SPT Only'
        elif is_fcfs: return 'FCFS Only'
        else: return 'Other Strategy'

    df['Strategy'] = df.apply(categorize_strategy, axis=1)

    # --- Analysis ---
    strategy_counts = df['Strategy'].value_counts()
    strategy_percentages = df['Strategy'].value_counts(normalize=True) * 100
    
    # NEW: Group by strategy and calculate the mean for key metrics
    strategy_analysis = df.groupby('Strategy')[['ChosenDuration', 'ChosenWaitTime']].mean().round(2)
    
    print("\n" + "="*55)
    print("      Agent Strategy Breakdown & Performance")
    print("="*55)
    print(f"Total Decisions Analyzed: {len(df)}\n")
    
    # Combine counts, percentages, and analysis into one table
    summary_df = pd.DataFrame({
        'Decisions': strategy_counts,
        'Percentage': strategy_percentages.round(1)
    })
    final_summary = summary_df.join(strategy_analysis)
    print(final_summary.to_string())
    
    # --- Visualization ---
    plt.style.use('ggplot') 
    fig, axes = plt.subplots(1, 2, figsize=(18, 7))
    fig.suptitle('Agent Strategy Analysis', fontsize=20)
    
    # Plot 1: Overall Strategy Distribution
    strategy_counts.sort_values().plot(kind='barh', ax=axes[0], color=['#d62728', '#2ca02c', '#ff7f0e', '#1f77b4'])
    axes[0].set_title('Overall Decision Strategy Distribution')
    axes[0].set_xlabel('Number of Decisions')
    for index, value in enumerate(strategy_counts.sort_values()):
        percentage = strategy_percentages[strategy_counts.sort_values().index[index]]
        axes[0].text(value, index, f' {percentage:.1f}%', va='center_baseline', ha='left', fontsize=10, weight='bold')

    # Plot 2: Performance Comparison by Strategy
    strategy_analysis.plot(kind='bar', ax=axes[1], rot=0)
    axes[1].set_title('Performance by Strategy')
    axes[1].set_ylabel('Average Time (seconds)')
    axes[1].set_xlabel('Strategy Type')
    for container in axes[1].containers:
        axes[1].bar_label(container, fmt='%.2f', label_type='edge')

    plt.tight_layout(rect=[0, 0, 1, 0.95])
    print("\nDisplaying plot... Close the plot window to exit.")
    plt.show()

if __name__ == '__main__':
    analyze_agent_logs(LOG_FILENAME)