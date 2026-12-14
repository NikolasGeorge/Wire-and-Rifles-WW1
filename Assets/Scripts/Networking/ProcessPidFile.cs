using System;
using System.IO;
using UnityEngine;

// Writes this process's id next to the .exe while it runs headless, so a
// .bat script can stop exactly this process (StopServer.bat, StopBots.bat)
// without touching a copy of the game someone is playing. Deleted on quit.
public static class ProcessPidFile
{
    public static void Write(string fileName)
    {
        if (Application.isEditor || !Application.isBatchMode)
        {
            return;
        }

        string path = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", fileName);

        try
        {
            File.WriteAllText(path, System.Diagnostics.Process.GetCurrentProcess().Id.ToString());
            Application.quitting += () => TryDelete(path);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Could not write " + fileName + ": " + exception.Message);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception)
        {
            // Read-only folder or already gone; the stop scripts cope either way.
        }
    }
}
