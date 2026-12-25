using System;
using System.IO;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using LabApi.Loader.Features.Plugins;
using MEC;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

public sealed partial class NightWinter : Plugin<CinemaConfig>
{
    public static NightWinter Instance { get; private set; }
    public override string Name => "NightWinter";
    public override string Author => "GOC / Site-02";
    public override string Description => "GOC Night Winter V18 / private audience production & lab screening";
    public override Version Version => new Version(18, 0, 0);
#if SL15
    public override Version RequiredApiVersion => new Version(2, 0, 0);
#else
    public override Version RequiredApiVersion => new Version(1, 1, 7);
#endif

    internal ILabEvidenceSink evidence = NullEvidenceSink.Instance;
    bool active;
    CoroutineHandle bridgeHandle;

    internal void Note(string msg)
    {
        Log.Info("[NIGHT WINTER] " + msg);
        evidence.AppendStatus(DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg + "\n");
    }

    public override void Enable()
    {
        Instance = this;
        Config?.Normalize();

        var envObs = Environment.GetEnvironmentVariable("OFFLINE_LAB_OBSERVER");
        var envEv = Environment.GetEnvironmentVariable("OFFLINE_LAB_EVIDENCE");
        bool labEnv = envObs == "1" && !string.IsNullOrEmpty(envEv) && Directory.Exists(envEv);

        var mode = Config != null ? Config.Mode : CinemaRunMode.Auto;
        bool useLab = mode == CinemaRunMode.Lab || (mode == CinemaRunMode.Auto && labEnv);
        if (useLab)
        {
            if (!labEnv)
            {
                Log.Warn("[NIGHT WINTER] Lab mode selected without valid OFFLINE_LAB_EVIDENCE; disabling.");
                return;
            }
            evidence = new FileEvidenceSink(Path.Combine(envEv, "night_winter"));
        }
        else
        {
            if (Config != null && !Config.ProductionEnabled)
            {
                Log.Info("[NIGHT WINTER] ProductionEnabled=false; plugin idle.");
                return;
            }
            evidence = NullEvidenceSink.Instance;
        }

        EnsureObserverHooks();
        active = true;
        ServerEvents.WaitingForPlayers += Waiting;
        Hook();
        TryRegisterWithGocSkills();
        bridgeHandle = Timing.RunCoroutine(BridgeHeartbeat());
        Note($"LabAPI ready. mode={(evidence.IsLab ? "Lab" : "Production")} private={(UsePrivatePublishing && observerHooksReady)}");
    }

    System.Collections.Generic.IEnumerator<float> BridgeHeartbeat()
    {
        int ticks = 0;
        while (active)
        {
            yield return Timing.WaitForSeconds(1.0f);
            if (!active) yield break;
            DrainPendingRestores();
            if (++ticks % 2 == 0 && !evidence.IsLab && (Config == null || Config.RegisterWithGocSkills) && !busy && !IsBridgeRegistered())
                TryRegisterWithGocSkills();
        }
    }

    partial void Hook();
    partial void Unhook();
    partial void OnMap();

    public override void Disable()
    {
        active = false;
        Timing.KillCoroutines(bridgeHandle);
        TryUnregisterFromGocSkills();
        ServerEvents.WaitingForPlayers -= Waiting;
        Unhook();
        if (ReferenceEquals(Instance, this)) Instance = null;
    }

    void Waiting()
    {
        if (!active) return;
        if (evidence.IsLab && (Server.Port < 9100 || Server.Port > 9299)) return;
        TryRegisterWithGocSkills();
        Timing.CallDelayed(1.33f, () =>
        {
            if (!active) return;
            try
            {
                TryRegisterWithGocSkills();
                OnMap();
            }
            catch (Exception ex) { Note(ex.ToString()); }
        });
    }

    static string V(Vector3 p) => string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.000},{1:0.000},{2:0.000}", p.x, p.y, p.z);
}
