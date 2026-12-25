using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

// Several batches in one start of Unity (each start takes some 15 s by itself):
// RUN=PackGuns,Whiskers,SetUpKit, batch SeveralFromCommandLine. One that fails does not stop the rest;
// the log says how long each took, and the exit code is 1 if any failed.
public static partial class SoldierAnimationSetup
{
    private static bool several;

    // The end of a batch: out, unless there are more to come.
    private static void Finished()
    {
        if (!several) EditorApplication.Exit(0);
    }

    public static void SeveralFromCommandLine()
    {
        several = true;
        var log = new StringBuilder("[Several]\n");
        bool failed = false;

        foreach (string name in (System.Environment.GetEnvironmentVariable("RUN") ?? "").Split(',').Where(n => n != ""))
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            string result = "done";

            try
            {
                MethodInfo batch = typeof(SoldierAnimationSetup).GetMethod(name + "FromCommandLine", BindingFlags.Public | BindingFlags.Static);
                if (batch == null) throw new System.ArgumentException("no such batch");
                batch.Invoke(null, null);
            }
            catch (System.Exception e)
            {
                failed = true;
                result = "FAILED: " + (e.InnerException ?? e);
            }

            log.Append("  ").Append(name).Append(": ").Append(result).Append(", ").Append(clock.Elapsed.TotalSeconds.ToString("0")).Append(" s\n");
        }

        several = false;
        AssetDatabase.SaveAssets();
        Debug.Log(log.ToString());
        if (Application.isBatchMode) EditorApplication.Exit(failed ? 1 : 0);
    }
}
