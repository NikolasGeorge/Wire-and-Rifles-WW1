using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using UnityEngine;

// The first time a piece of code runs, the game stops to translate it for the processor: 30 ms
// for the first man who fell limp, a third of a second as the match came up. Here it is all
// done beforehand, a little every frame while the player looks at the menu. Neither the look
// nor the rules change by it. Not in the editor, where it would only slow Play down.
public class WarmUp : MonoBehaviour
{
    private const double PerFrame = 3.0;        // milliseconds
    private const double PerFrameHeadless = 6.0;

    public static bool Busy { get; private set; }

    private readonly Queue<MethodBase> waiting = new Queue<MethodBase>();
    private int done, frames;
    private double spent;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (Application.isEditor) return;
        var host = new GameObject("WarmUp");
        DontDestroyOnLoad(host);
        host.AddComponent<WarmUp>();
        Busy = true;
    }

    private void Start()
    {
        Gather(typeof(WarmUp).Assembly);
        Gather(typeof(FishNet.InstanceFinder).Assembly);
    }

    private void Gather(Assembly assembly)
    {
        const BindingFlags Own = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        Type[] types;

        try { types = assembly.GetTypes(); }
        catch (ReflectionTypeLoadException some) { types = some.Types; }

        foreach (Type type in types)
        {
            if (type == null || type.ContainsGenericParameters || type.IsInterface) continue;

            foreach (MethodInfo method in type.GetMethods(Own)) Add(method);
            foreach (ConstructorInfo made in type.GetConstructors(Own & ~BindingFlags.Static)) Add(made);
        }
    }

    private void Add(MethodBase method)
    {
        const MethodImplAttributes NotOurs = MethodImplAttributes.InternalCall | MethodImplAttributes.Runtime;

        if (!method.IsAbstract && !method.ContainsGenericParameters && (method.Attributes & MethodAttributes.PinvokeImpl) == 0
            && (method.GetMethodImplementationFlags() & NotOurs) == 0)
        {
            waiting.Enqueue(method);
        }
    }

    private void Update()
    {
        long from = Stopwatch.GetTimestamp();
        double most = FrontAmbience.Headless ? PerFrameHeadless : PerFrame, ms = 0.0;

        while (waiting.Count > 0 && ms < most)
        {
            try
            {
                waiting.Dequeue().MethodHandle.GetFunctionPointer();
                done++;
            }
            catch (Exception)
            {
                // Then it is translated when it is needed, as before.
            }

            ms = (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency;
        }

        spent += ms;
        frames++;

        if (waiting.Count == 0)
        {
            UnityEngine.Debug.Log("[WarmUp] " + done + " methods in " + spent.ToString("0") + " ms over " + frames + " frames");
            Busy = false;
            Destroy(gameObject);
        }
    }
}
