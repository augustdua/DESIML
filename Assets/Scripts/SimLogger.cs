using UnityEngine;
using System.IO;
using System;

/// <summary>
/// A static logger class to handle writing simulation events to a text file.
/// </summary>
public static class SimLogger
{
    private static StreamWriter _writer;
    private static string _logFilePath;

    /// <summary>
    /// Initializes the logger. Must be called once at the start of the simulation.
    /// It creates a new log file for each simulation session.
    /// </summary>
    public static void Initialize()
    {
        try
        {
            // Place the log file in the project's root directory (one level up from Assets).
            _logFilePath = Path.Combine(Application.dataPath, "..", "simulation_log.txt");

            // Create a new file, overwriting any previous log file.
            _writer = new StreamWriter(_logFilePath, false); // false = overwrite

            _writer.WriteLine("===== Simulation Log =====");
            _writer.WriteLine($"Log Session Started: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            _writer.WriteLine("--------------------------------------------------");
            _writer.Flush(); // Ensure the header is written immediately.
        }
        catch (Exception e)
        {
            Debug.LogError($"[SimLogger] Failed to initialize logger: {e.Message}");
            _writer = null;
        }
    }

    /// <summary>
    /// Writes a formatted message to the log file.
    /// </summary>
    /// <param name="simTime">The current simulation time.</param>
    /// <param name="message">The log message.</param>
    public static void Log(float simTime, string message)
    {
        // Only write if the logger was initialized successfully.
        if (_writer == null) return;

        _writer.WriteLine($"[Time: {simTime:F2}] {message}");
    }

    /// <summary>
    /// Closes the logger. Must be called when the application quits to save the file correctly.
    /// </summary>
    public static void Close()
    {
        if (_writer != null)
        {
            _writer.WriteLine("--------------------------------------------------");
            _writer.WriteLine($"Log Session Ended: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            _writer.Flush();
            _writer.Close();
            _writer = null;
            Debug.Log($"[SimLogger] Log file saved to: {_logFilePath}");
        }
    }
}