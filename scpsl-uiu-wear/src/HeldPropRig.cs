#nullable enable annotations
// GOC adaptation of the local SkinOverlay action template.
using System;
using System.Collections.Generic;
using System.Reflection;
using InventorySystem.Items.Firearms;
using InventorySystem.Items.Firearms.Extensions;
using InventorySystem.Items.Pickups;
using LabApi.Features.Wrappers;
using Mirror;
using RelativePositioning;
using UnityEngine;
using Logger = LabApi.Features.Console.Logger;
using PrimitiveFlags = AdminToys.PrimitiveFlags;

namespace UiuMotion;

// One locked cosmetic pickup at most. Hand and heading are computed locally.
public sealed class HeldPropRig : IDisposable
{
    private ushort lastSerial;
    private static readonly HashSet<ushort> LockedDecorativeSerials = new();
    private static readonly Dictionary<ItemType, Quaternion> CalibratedWeaponRotCache = new();

    private static readonly FieldInfo? ServerWriteDelegateField =
        typeof(PickupStandardPhysics).GetField("_serverWriteRigidbody", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly MethodInfo? ServerSetSyncDataMethod =
        typeof(PickupPhysicsModule).GetMethod("ServerSetSyncData", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly MethodInfo? ServerSendRpcMethod =
        typeof(PickupPhysicsModule).GetMethod("ServerSendRpc", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo? BarrelLocalDirField =
        typeof(BarrelTipExtension).GetField("_localDirection", BindingFlags.NonPublic | BindingFlags.Instance);

    private readonly Player _owner;
    private Vector3 palm;
    private Quaternion palmRotation, heading;
    internal static int ActiveCount => LockedDecorativeSerials.Count;
    internal bool Hidden => !Visible || _owner.IsNpc || !(_owner.Connection is NetworkConnectionToClient c)
        || !_activePickup.NetworkIdentity.observers.ContainsKey(c.connectionId);
    internal bool Visible => _activePickup != null && !_activePickup.IsDestroyed;
    internal bool IsObservedBy(NetworkConnectionToClient? conn)
    {
        if (!Visible || conn == null || !conn.isReady) return false;
        var id = _activePickup!.NetworkIdentity;
        return id != null && id.netId != 0 &&
               id.observers.ContainsKey(conn.connectionId) &&
               conn.observing != null && conn.observing.Contains(id);
    }
    internal int Writes {get;private set;}
    internal int Generation {get;private set;}

    private Pickup? _activePickup;
    private ItemType _currentItemType = ItemType.None;
    private HeldPropKind _currentKind = HeldPropKind.None;
    private Vector3 _lastSyncedPos;
    private Quaternion _lastSyncedRot = Quaternion.identity;
    private float _wearerHideTimer;
    private bool _calibratedThisSpawn;
    private bool _disposed;
    private float snapshotAt;
    private bool movingPickup;
    private int lastObservers;

    public static bool IsDecorativePickup(ushort serial) => LockedDecorativeSerials.Contains(serial);

    private static readonly FieldInfo? Order = typeof(PickupStandardPhysics)
        .GetField("_serverOrderClock",BindingFlags.Instance|BindingFlags.NonPublic);
    private readonly WaypointToy? anchor;
    private readonly byte waypoint;
    private readonly Action<NetworkWriter> localWriter;
    private readonly HashSet<NetworkConnectionToClient> known = new();
    private Vector3 socket,relativePos,lastLocal;
    private Quaternion inverseWrist,relativeRot,lastLocalRot;
    private bool precision,placed,initialWorld;
    private float refresh;
    private int sinceSnapshot;
    internal bool LocalGrip => placed && Visible && GripClock;
    internal static bool CanAnchor(){
        if(Order?.FieldType!=typeof(byte)||PhysicsTick==null||Frozen==null||
           ServerWriteDelegateField==null||ServerSetSyncDataMethod==null||ServerSendRpcMethod==null)return false;
        // Leave a reserve for moving platforms in crowded custom maps.
        int free=0;
        for(int i=1;i<255;i++)
            if(!WaypointBase.TryGetWaypoint((byte)i,out WaypointBase _) && ++free>=9)return true;
        return false;
    }
    private readonly Action<Pickup>? _syncViewers;
    public HeldPropRig(Player owner,WaypointToy? joint=null,Action<Pickup>? syncViewers=null){
        _owner=owner;
        _syncViewers=syncViewers;
        localWriter=WriteLocal;
        if(joint==null)return;
        for(int i=1;i<255;i++){
            if(WaypointBase.TryGetWaypoint((byte)i,out WaypointBase w)&&
               w is AdminToyWaypoint && w.transform==joint.Transform){
                waypoint=(byte)i;anchor=joint;
                break;
            }
        }
    }
    internal bool AddViewer(NetworkConnectionToClient conn){
        if(_activePickup==null||_activePickup.IsDestroyed||conn==null||!conn.isReady)return false;
        if(_owner!=null&&!_owner.IsNpc&&_owner.ReferenceHub!=null&&conn==_owner.ReferenceHub.connectionToClient)return false;
        Shell.AddSingle(_activePickup.NetworkIdentity,conn);
        return true;
    }
    internal void RemoveViewer(NetworkConnectionToClient conn){
        if(_activePickup==null||_activePickup.IsDestroyed||conn==null)return;
        var id=_activePickup.NetworkIdentity;
        if(id==null)return;
        bool remObs=id.observers.Remove(conn.connectionId);
        bool remConn=conn.observing!=null && conn.observing.Remove(id);
        if((remObs||remConn)&&conn.isReady&&id.netId!=0)conn.Send(new ObjectHideMessage{netId=id.netId});
    }
    // Native frozen pickup format. Leave the module's sequence continuous
    // across a normal world-space spawn, local motion and any fallback.
    private void WriteLocal(NetworkWriter w){
        var module=_activePickup!.PickupStandardPhysics;
        byte order=(byte)Order!.GetValue(module);
        Order.SetValue(module,unchecked((byte)(order+1)));
        w.WriteByte(order);
        var p=relativePos*256f;
        new RelativePosition(waypoint,(short)Mathf.RoundToInt(p.x),(short)Mathf.RoundToInt(p.y),
            (short)Mathf.RoundToInt(p.z),false).Write(w);
        LowPrecisionQuaternionSerializer.WriteLowPrecisionQuaternion(w,new LowPrecisionQuaternion(relativeRot));
    }
    private bool Attached(Pickup item){
        if(!GripClock||anchor==null||anchor.IsDestroyed||waypoint==0||
           !WaypointBase.TryGetWaypoint(waypoint,out WaypointBase w)||w.transform!=anchor.Transform)return false;
        var views=item.NetworkIdentity.observers;
        foreach(var view in views.Values){
            if(!anchor.Base.netIdentity.observers.ContainsKey(view.connectionId))return false;
        }
        return true;
    }
    // A world-space snapshot is valid for a late joiner even before the waypoint
    // has registered. Publish a fresh relative pose after the observer appears.
    private void PublishLocal(Pickup item,Vector3 worldPos,Quaternion worldRot){
        var views=item.NetworkIdentity.observers;
        bool changed=known.Count!=views.Count;
        if(!changed)foreach(var c in views.Values)if(!known.Contains(c)){changed=true;break;}
        if(changed){
            known.Clear();
            foreach(var c in views.Values)known.Add(c);
        }
        relativePos=inverseWrist*(worldPos-socket);
        relativeRot=inverseWrist*worldRot;
        var now=Time.unscaledTime;
        bool send=!placed||changed||now>=refresh||
            (relativePos-lastLocal).sqrMagnitude>(precision?.000016f:.000324f)||
            Mathf.Abs(Quaternion.Dot(relativeRot,lastLocalRot))<(precision?.99996f:.99813f);
        if(!send)return;
        var mod=item.PickupStandardPhysics;
        // Bound order distance to the initial pose on clients joining mid-round.
        if(sinceSnapshot>=90){
            rpcArgs[0]=ServerWriteDelegateField!.GetValue(mod);
            ServerSetSyncDataMethod!.Invoke(mod,rpcArgs);
            sinceSnapshot=0;
        }
        rpcArgs[0]=localWriter;
        ServerSendRpcMethod!.Invoke(mod,rpcArgs);
        sinceSnapshot++;
        Writes++;
        // Reliable pickup channel: send immediately on attach/observer change,
        // follow up once after 0.24s for late-registering client waypoints,
        // then stay silent until observers or the local pose actually change.
        refresh=changed||!placed?now+.24f:float.PositiveInfinity;
        placed=true;lastLocal=relativePos;lastLocalRot=relativeRot;
    }

    internal void Place(Vector3 hand, Quaternion rotation, Quaternion yaw, BonePoseFrame pose, float dt,Quaternion wrist,Vector3 palmOffset,bool precise)
    {
        inverseWrist=Quaternion.Inverse(wrist);
        socket=hand-wrist*palmOffset;
        precision=precise;
        palm=hand; palmRotation=rotation; heading=yaw;
        var item=pose.ActiveProp==HeldPropKind.None ? ItemType.None : pose.ActiveItemType;
        UpdateProp(item,pose.ActiveProp,pose.WeaponWorldPitchOffset,pose.WeaponWorldYawOffset,dt);
    }

    public void UpdateProp(ItemType itemType, HeldPropKind kind, float weaponPitch, float weaponYaw, float dt)
    {
        if (_disposed) return;

        if (itemType != _currentItemType)
        {
            DestroyCurrentPickup();
            _currentItemType = itemType;
            _currentKind = kind;

            if (itemType != ItemType.None)
                SpawnRealPickup(itemType, kind, weaponPitch, weaponYaw);
        }
        else
        {
            _currentKind = kind;
        }

        if (_activePickup == null || _activePickup.IsDestroyed)
            return;

        if (!_calibratedThisSpawn)
            _calibratedThisSpawn = TryCalibrateFirearmOrientation(_currentItemType, _activePickup);

        ComputeTargetTransform(_currentItemType, _currentKind, weaponPitch, weaponYaw, out Vector3 worldPos, out Quaternion worldRot);

        bool moved = (worldPos - _lastSyncedPos).sqrMagnitude > 0.00010f ||
                     Mathf.Abs(Quaternion.Dot(worldRot, _lastSyncedRot)) < .99992f;

        // The physics RPC drives existing clients. The replicated byte list
        // is a join snapshot, refreshed on spawn, periodically and at rest.
        var now=Time.unscaledTime;
        int viewers=_activePickup.NetworkIdentity.observers.Count;
        bool joined=viewers>lastObservers;
        lastObservers=viewers;
        if (moved || movingPickup || joined || placed || (anchor!=null&&!nativeOnly&&Time.unscaledTime>=refresh))
        {
            bool snapshot=joined || !moved || now>=snapshotAt;
            ApplyPickupTransform(_activePickup, worldPos, worldRot, snapshot, moved);
            movingPickup=moved;
            _lastSyncedPos = worldPos;
            _lastSyncedRot = worldRot;
        }

        if (_wearerHideTimer > 0f)
        {
            _wearerHideTimer -= dt;
            if (_wearerHideTimer <= 0f)
            {
                HidePickupFromWearer(_activePickup);
                _wearerHideTimer = .5f;
            }
        }
    }

    private void SpawnRealPickup(ItemType type, HeldPropKind kind, float weaponPitch, float weaponYaw)
    {
        try
        {
            ComputeTargetTransform(type, kind, weaponPitch, weaponYaw, out Vector3 worldPos, out Quaternion worldRot);
            Pickup? pickup = Pickup.Create(type, worldPos, worldRot, Vector3.one, networkSpawn: false);
            if (pickup == null)
                return;

            _activePickup = pickup;
            initialWorld=true;
            refresh=Time.unscaledTime+.18f;
            pickup.IsLocked = true;

            Rigidbody? rb = pickup.Rigidbody;
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.useGravity = false;
                rb.detectCollisions = false;
            }

            if (pickup.GameObject != null)
            {
                Collider[] cols = pickup.GameObject.GetComponentsInChildren<Collider>(includeInactive: true);
                for (int i = 0; i < cols.Length; i++)
                {
                    if (cols[i] != null) cols[i].enabled = false;
                }
            }

            if(_syncViewers!=null&&Shell.CanCullObservers)pickup.NetworkIdentity.visible=Visibility.ForceHidden;
            pickup.Spawn();
            Generation++;
            _syncViewers?.Invoke(pickup);
            lastSerial=pickup.Serial;
            LockedDecorativeSerials.Add(lastSerial);

            _calibratedThisSpawn = TryCalibrateFirearmOrientation(type, pickup);
            ComputeTargetTransform(type, kind, weaponPitch, weaponYaw, out worldPos, out worldRot);
            _lastSyncedPos = worldPos;
            _lastSyncedRot = worldRot;
            ApplyPickupTransform(pickup, worldPos, worldRot, true);
            movingPickup=false;
            lastObservers=pickup.NetworkIdentity.observers.Count;

            HidePickupFromWearer(pickup);
            _wearerHideTimer = 0.20f;
        }
        catch (Exception ex)
        {
            DestroyCurrentPickup();
            Logger.Warn($"[UiuWear] 生成实体手持物 {type} 失败：{ex.Message}");
        }
    }

    private void ComputeTargetTransform(
        ItemType type,
        HeldPropKind kind,
        float weaponPitch,
        float weaponYaw,
        out Vector3 worldPos,
        out Quaternion worldRot)
    {
        if (kind == HeldPropKind.Rifle || kind == HeldPropKind.HeavyGun || kind == HeldPropKind.Shotgun || kind == HeldPropKind.Disruptor)
        {
            // 与 ActionStateMachine.ApplyTwoHandWeaponIK 共享完全一致的瞄准旋转 + 自动枪口朝向标定（零拿反！）
            Quaternion aimRot = heading * Quaternion.Euler(weaponPitch, weaponYaw, 0f);
            Quaternion prefabFix = GetWeaponPrefabForwardFix(type);
            worldRot = aimRot * prefabFix;

            Vector3 rightHandWorld = palm;
            Vector3 gripToCenter = kind switch
            {
                HeldPropKind.Disruptor => new Vector3(0.00f, 0.065f, 0.050f),
                HeldPropKind.HeavyGun => new Vector3(0.00f, 0.060f, 0.090f),
                HeldPropKind.Shotgun => new Vector3(0.00f, 0.052f, 0.055f),
                _ => new Vector3(0.00f, 0.055f, 0.048f),
            };
            worldPos = rightHandWorld + aimRot * gripToCenter;
            return;
        }

        if (kind == HeldPropKind.MicroHID)
        {
            Quaternion aimRot = heading * Quaternion.Euler(weaponPitch, weaponYaw, 0f);
            Quaternion prefabFix = GetWeaponPrefabForwardFix(type);
            worldRot = aimRot * prefabFix;
            Vector3 gripToCenter = new Vector3(-0.01f, 0.042f, 0.145f);
            worldPos = palm + aimRot * gripToCenter;
            return;
        }

        if (kind == HeldPropKind.Pistol)
        {
            Quaternion aimRot = heading * Quaternion.Euler(weaponPitch, weaponYaw, 0f);
            Quaternion prefabFix = GetWeaponPrefabForwardFix(type);
            worldRot = aimRot * prefabFix;
            Vector3 gripToCenter = new Vector3(0f, 0.048f, 0.036f);
            worldPos = palm + aimRot * gripToCenter;
            return;
        }

        Vector3 localPos;
        Vector3 localEuler;

        switch (kind)
        {
            case HeldPropKind.Scp1509:
                localPos = new Vector3(0f, 0.05f, 0.10f);
                localEuler = new Vector3(-12f, 0f, 0f);
                break;

            case HeldPropKind.Melee:
                localPos = new Vector3(0f, 0.04f, 0.08f);
                localEuler = new Vector3(-20f, 0f, 0f);
                break;

            case HeldPropKind.Radio:
                worldPos=palm+heading*new Vector3(.007f,.032f,.012f);
                worldRot=heading*Quaternion.Euler(-7f,175f,7f);
                return;

            case HeldPropKind.Grenade:
            case HeldPropKind.ThrowOrb:
                localPos = new Vector3(0f, 0.015f, 0.025f);
                localEuler = Vector3.zero;
                break;

            case HeldPropKind.Medkit:
                worldPos=palm+heading*new Vector3(-.05f,.012f,.028f);
                worldRot=heading*Quaternion.Euler(8f,90f,0);
                return;

            case HeldPropKind.Syringe:
                localPos = new Vector3(0f, 0.02f, 0.02f);
                localEuler = new Vector3(90f, 0f, 0f);
                break;

            case HeldPropKind.Pills:
                localPos = new Vector3(0f, 0.02f, 0.02f);
                localEuler = new Vector3(15f, 0f, 0f);
                break;

            case HeldPropKind.Drink:
                localPos = new Vector3(0f, 0.04f, 0.03f);
                localEuler = new Vector3(8f, 0f, 0f);
                break;

            case HeldPropKind.Headgear:
                localPos = new Vector3(-0.04f, 0.02f, 0.05f);
                localEuler = new Vector3(10f, 180f, 0f);
                break;

            case HeldPropKind.Canister:
                localPos = new Vector3(-0.07f, 0.05f, 0.06f);
                localEuler = Vector3.zero;
                break;

            case HeldPropKind.Gramophone:
                localPos = new Vector3(-0.06f, 0.05f, 0.06f);
                localEuler = new Vector3(0f, -25f, 0f);
                break;

            case HeldPropKind.Keycard:
                localPos = new Vector3(0f, 0.01f, 0.04f);
                localEuler = new Vector3(75f, 0f, 0f);
                break;

            case HeldPropKind.Flashlight:
                localPos = new Vector3(0f, 0.01f, 0.05f);
                localEuler = new Vector3(90f, 0f, 0f);
                break;

            case HeldPropKind.Lantern:
                localPos = new Vector3(0f, -0.07f, 0.06f);
                localEuler = new Vector3(-65f, 0f, 0f);
                break;

            case HeldPropKind.Coin:
                localPos = new Vector3(0f, 0.02f, 0.04f);
                localEuler = new Vector3(0f, 0f, 0f);
                break;

            default:
                localPos = Vector3.zero;
                localEuler = Vector3.zero;
                break;
        }

        worldPos = palm + palmRotation * localPos;
        worldRot = palmRotation * Quaternion.Euler(localEuler);
    }

    private static Quaternion GetWeaponPrefabForwardFix(ItemType type)
    {
        if (CalibratedWeaponRotCache.TryGetValue(type, out Quaternion cached))
            return cached;

        // 首帧兜底：3-X 粒子瓦解者 Pickup 预制件默认沿 -Z 建模，直接修正 180° 防止首帧拿反
        return type switch
        {
            ItemType.ParticleDisruptor => Quaternion.Euler(0f, 180f, 0f),
            _ => Quaternion.identity,
        };
    }

    /// <summary>
    /// 运行时自动检测 FirearmPickup.Worldmodel 的 BarrelTipExtension，
    /// </summary>
    private static bool TryCalibrateFirearmOrientation(ItemType type, Pickup pickup)
    {
        if (CalibratedWeaponRotCache.ContainsKey(type))
            return true;

        if (pickup.Base is not InventorySystem.Items.Firearms.FirearmPickup fp)
            return true;

        FirearmWorldmodel? wm = fp.Worldmodel;
        if (wm == null)
            return false;

        try
        {
            if (wm.TryGetExtension(out BarrelTipExtension tip) && tip != null)
            {
                Transform rootTr = fp.transform;
                Vector3 localDir = rootTr.InverseTransformDirection(tip.WorldspaceDirection);
                if (localDir.sqrMagnitude < 0.01f && BarrelLocalDirField != null)
                {
                    Vector3 rawDir = (Vector3)BarrelLocalDirField.GetValue(tip);
                    localDir = rootTr.InverseTransformDirection(tip.transform.TransformDirection(rawDir));
                }

                float horiz = Mathf.Sqrt(localDir.x * localDir.x + localDir.z * localDir.z);
                if (horiz > 0.25f)
                {
                    // 使局部枪口向量 (localDir.x, localDir.z) 经 Ry(yawFix) 旋转后严格对齐 +Z
                    float yawFix = -Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
                    Quaternion fix = Quaternion.Euler(0f, yawFix, 0f);
                    CalibratedWeaponRotCache[type] = fix;

                    return true;
                }
            }
        }
        catch
        {
        }

        return false;
    }

    // Only the locked cosmetic pickup we created is carried by the grip.
    // Its native drop simulation also sends a wake packet and a rest
    // snapshot on position changes. After it has settled, let just the
    // grip publish through the stock writer. Leave every other pickup alone.
    private static readonly MethodInfo? PhysicsTick = typeof(PickupStandardPhysics)
        .GetMethod("OnUpdate", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly PropertyInfo? Frozen = typeof(PickupStandardPhysics)
        .GetProperty("ServerSendFreeze", BindingFlags.NonPublic | BindingFlags.Instance);
    private Action? dropTick;
    internal bool GripClock => dropTick!=null;
    private bool nativeOnly;
    private void RestorePhysics(){
        if(dropTick!=null)StaticUnityMethods.OnUpdate+=dropTick;
        dropTick=null;
    }
    private void UseGripClock(Pickup pickup){
        if(dropTick!=null||nativeOnly || PhysicsTick==null || Frozen==null ||
            !pickup.IsLocked || pickup.Serial!=lastSerial || !IsDecorativePickup(lastSerial))return;
        var body=pickup.Rigidbody;
        var module=pickup.PickupStandardPhysics;
        if(body==null || !body.isKinematic || body.detectCollisions || module==null)return;
        if(!(Frozen.GetValue(module) is true))return;
        var tick=(Action)PhysicsTick.CreateDelegate(typeof(Action),module);
        StaticUnityMethods.OnUpdate-=tick;
        dropTick=tick;
    }
    private readonly object[] rpcArgs=new object[1];
    private bool reportedSync;
    private void ApplyPickupTransform(Pickup pickup, Vector3 worldPos, Quaternion worldRot, bool snapshot,bool sendMotion=true)
    {
        try
        {
            // This display pickup is already kinematic, non-colliding and
            // gravity-free at spawn. Only publish the held pose while moving.
            if(!initialWorld && ServerWriteDelegateField!=null && ServerSetSyncDataMethod!=null &&
                ServerSendRpcMethod!=null && pickup.PickupStandardPhysics!=null &&
                dropTick==null && ServerWriteDelegateField.GetValue(pickup.PickupStandardPhysics)!=null)
                UseGripClock(pickup);
            // The network writer samples the rigidbody immediately. Updating
            // its pose atomically avoids reading the previous physics tick.
            var rb=pickup.Rigidbody;
            if(rb!=null && rb.isKinematic){
                rb.position=worldPos;
                rb.rotation=worldRot;
                // A decorative, kinematic pickup is never in free flight. A
                // transform write can wake Unity physics and cause a second
                // update plus another settled-state snapshot on the next tick.
                if(!rb.IsSleeping())rb.Sleep();
            }else pickup.GameObject.transform.SetPositionAndRotation(worldPos,worldRot);

            if(Attached(pickup)){
                PublishLocal(pickup,worldPos,worldRot);
                return;
            }
            if(placed){snapshot=true;sendMotion=true;placed=false;}
            refresh=Time.unscaledTime+.35f;
            initialWorld=false;
            Writes++;
            if (pickup.PickupStandardPhysics != null &&
                ServerWriteDelegateField != null &&
                ServerSetSyncDataMethod != null &&
                ServerSendRpcMethod != null)
            {
                object? writer = ServerWriteDelegateField.GetValue(pickup.PickupStandardPhysics);
                if (writer != null)
                {
                    rpcArgs[0]=writer;
                    if(snapshot)
                    {
                        ServerSetSyncDataMethod.Invoke(pickup.PickupStandardPhysics,rpcArgs);
                        snapshotAt=Time.unscaledTime+2.5f;
                    }
                    if(sendMotion)
                        ServerSendRpcMethod.Invoke(pickup.PickupStandardPhysics,rpcArgs);
                }
            }
        }
        catch(Exception ex)
        {
            RestorePhysics();
            placed=false;nativeOnly=true;
            if(!reportedSync)Logger.Warn("[UiuWear] Held item sync: "+ex.Message);
            reportedSync=true;
        }
        finally {rpcArgs[0]=null;}
    }

    private void HidePickupFromWearer(Pickup pickup)
    {
        if (_owner == null || _owner.IsNpc)
            return;

        NetworkConnectionToClient? conn = _owner.ReferenceHub != null ? _owner.ReferenceHub.connectionToClient : null;
        NetworkIdentity? netId = pickup.NetworkIdentity;
        if (conn == null || netId == null)
            return;

        try
        {
            if (netId.observers != null && netId.observers.Remove(conn.connectionId))
            {
                conn.observing.Remove(netId);
                conn.Send(new ObjectHideMessage { netId = netId.netId });
            }
        }
        catch
        {
        }
    }

    private void DestroyCurrentPickup()
    {
        if (_activePickup == null) return;

        try
        {
            if(!_activePickup.IsDestroyed)RestorePhysics();
            else dropTick=null;
            placed=false;known.Clear();sinceSnapshot=0;nativeOnly=false;
            if(lastSerial!=0)LockedDecorativeSerials.Remove(lastSerial);
            lastSerial=0;
            if (!_activePickup.IsDestroyed)
                _activePickup.Destroy();
        }
        catch
        {
        }
        finally
        {
            _activePickup = null;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        DestroyCurrentPickup();
    }
}
