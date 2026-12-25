using System;
using System.IO;
using LabApi.Events.Handlers;
using LabApi.Features.Wrappers;
using LabApi.Loader.Features.Plugins;
using MEC;
using UnityEngine;
using Log = LabApi.Features.Console.Logger;

public sealed partial class GocLive : Plugin<GocLiveConfig>
{
    public static GocLive Instance { get; private set; }
    public override string Name => "GocLive";
    public override string Author => "GOC / Site-02";
    public override string Description => "GOC airlift 2.0 / private audience production & local multiplayer screening";
    public override Version Version => new Version(2, 0, 0);
    public override Version RequiredApiVersion => new Version(1, 1, 7);

    internal ILabEvidenceSink evidence = NullEvidenceSink.Instance;
    bool active;

    internal void Note(string msg)
    {
        Log.Info("[GOC] " + msg);
        evidence.AppendStatus(DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg + "\n");
    }

    public override void Enable()
    {
        Instance = this;
        Config?.Normalize();

        var envObs = Environment.GetEnvironmentVariable("OFFLINE_LAB_OBSERVER");
        var envEv = Environment.GetEnvironmentVariable("OFFLINE_LAB_EVIDENCE");
        bool labEnv = envObs == "1" && !string.IsNullOrEmpty(envEv) && Directory.Exists(envEv);

        var mode = Config != null ? Config.Mode : GocLiveRunMode.Auto;
        bool useLab = mode == GocLiveRunMode.Lab || (mode == GocLiveRunMode.Auto && labEnv);
        if (useLab)
        {
            if (!labEnv)
            {
                Log.Warn("[GOC] Lab mode selected without valid OFFLINE_LAB_EVIDENCE; disabling.");
                return;
            }
            evidence = new FileEvidenceSink(Path.Combine(envEv, "goc"));
        }
        else
        {
            if (Config != null && !Config.ProductionEnabled)
            {
                Log.Info("[GOC] ProductionEnabled=false; plugin idle.");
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

    CoroutineHandle bridgeHandle;

    System.Collections.Generic.IEnumerator<float> BridgeHeartbeat()
    {
        int ticks = 0;
        while (active)
        {
            yield return Timing.WaitForSeconds(1.0f);
            if (!active) yield break;
            DrainPendingRestores();
            if (++ticks % 2 == 0 && !evidence.IsLab && Config != null && Config.RegisterWithGocSkills && !busy && !IsBridgeRegistered())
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
