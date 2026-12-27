#nullable enable annotations
// GOC adaptation of the local SkinOverlay action template.
using System;
using UnityEngine;

namespace UiuMotion;

public enum HeldPropKind
{
    None = 0,
    Rifle = 1,
    HeavyGun = 2,
    Shotgun = 3,
    Pistol = 4,
    Melee = 5,
    Scp1509 = 6,
    MicroHID = 7,
    Disruptor = 8,
    Grenade = 9,
    ThrowOrb = 10,
    Medkit = 11,
    Syringe = 12,
    Pills = 13,
    Drink = 14,
    Headgear = 15,
    Canister = 16,
    Gramophone = 17,
    Radio = 18,
    Keycard = 19,
    Flashlight = 20,
    Lantern = 21,
    Coin = 22,
}

public enum MicroHidLiveState
{
    Standby = 0,
    Charging = 1,
    Firing = 2,
    WindingDown = 3,
}

public enum MedicalAnimKind
{
    Medkit = 0,
    Adrenaline = 1,
    Pills = 2,
    Drink = 3,
    Headgear = 4,
    Canister = 5,
    Gramophone = 6,
}

public enum DummyActionPreset
{
    None = 0,
    Idle = 1,
    Walk = 2,
    Sprint = 3,
    Crouch = 4,
    Jump = 5,
    Gun = 6,
    HeavyGun = 7,
    Shotgun = 8,
    Pistol = 9,
    Aim = 10,
    Shoot = 11,
    Reload = 12,
    Melee = 13,
    Scp1509 = 14,
    MicroHID = 15,
    Disruptor = 16,
    Radio = 17,
    Flash = 18,
    Throw = 19,
    ThrowOrb = 20,
    Med = 21,
    Adrenaline = 22,
    Pills = 23,
    Drink = 24,
    Headgear = 25,
    Canister = 26,
    Gramophone = 27,
    Lantern = 28,
    Coin = 29,
    Item = 30,
    Interact = 31,
    Surrender = 32,
    AllCycle = 33,
}

public struct BonePoseFrame
{
    public Vector3 PelvisOffset;
    public Vector3 PelvisEuler;
    public Vector3 TorsoEuler;
    public Vector3 HeadEuler;

    public Vector3 LeftUpperArmEuler;
    public Vector3 LeftForearmEuler;
    public Vector3 RightUpperArmEuler;
    public Vector3 RightForearmEuler;

    public Vector3 LeftThighEuler;
    public Vector3 LeftShinEuler;
    public Vector3 RightThighEuler;
    public Vector3 RightShinEuler;

    public Vector3 HandPropLocalPos;
    public Vector3 HandPropLocalEuler;

    public HeldPropKind ActiveProp;
    public ItemType ActiveItemType;
    public float WeaponWorldPitchOffset;
    public float WeaponWorldYawOffset;
    public float MuzzleFlash01;
    public bool MuzzleFlashIsEnergy;
}

/// <summary>
/// 丝滑全动作迁移状态机（内置逐关节弹簧阻尼混合 + 自然重心偏移 + 近战连斩/蓄力重击）：
/// 消除动作切换时的机械瞬移与僵硬感，全面覆盖待机/行走/冲刺/蹲起/跳跃落地/拿枪/瞄准/开枪/换弹/近战/手持物/扔投掷物/用药/交互。
/// </summary>
public sealed class ActionStateMachine
{
    private static readonly DummyActionPreset[] CycleOrder =
    {
        DummyActionPreset.Idle,
        DummyActionPreset.Walk,
        DummyActionPreset.Sprint,
        DummyActionPreset.Crouch,
        DummyActionPreset.Jump,
        DummyActionPreset.Gun,
        DummyActionPreset.HeavyGun,
        DummyActionPreset.Shotgun,
        DummyActionPreset.Pistol,
        DummyActionPreset.Aim,
        DummyActionPreset.Shoot,
        DummyActionPreset.Reload,
        DummyActionPreset.Melee,
        DummyActionPreset.Scp1509,
        DummyActionPreset.MicroHID,
        DummyActionPreset.Disruptor,
        DummyActionPreset.Radio,
        DummyActionPreset.Flash,
        DummyActionPreset.Throw,
        DummyActionPreset.ThrowOrb,
        DummyActionPreset.Med,
        DummyActionPreset.Adrenaline,
        DummyActionPreset.Pills,
        DummyActionPreset.Drink,
        DummyActionPreset.Headgear,
        DummyActionPreset.Canister,
        DummyActionPreset.Gramophone,
        DummyActionPreset.Lantern,
        DummyActionPreset.Coin,
        DummyActionPreset.Item,
        DummyActionPreset.Interact,
        DummyActionPreset.Surrender,
    };

    private float _time;
    private float _gaitPhase;
    private float _smoothedSpeed;
    private float _smoothedCrouch;
    private float _sprintHold;
    private float _aimBlend;
    private float _airBlend;
    private float _landImpact;
    private bool _wasGrounded = true;

    // 瞬态/持续动作
    private float _shootRecoil;
    private float _muzzleFlash;
    private float _reloadTimer;
    private float _reloadDuration = 2.1f;
    private float _throwTimer;
    private float _throwDuration = 0.88f;
    private float _interactTimer;
    private float _interactDuration = 0.55f;

    // 近战挥砍与重击 + 特殊装备 & 全物品瞬态动作（弹硬币 / 转左轮 / 霰弹泵动 / 干击 / 退弹 / 检视 / 拾取 / 丢弃 / 整甲 / 投降）
    private float _meleeTimer;
    private float _meleeDuration = 0.62f;
    private int _meleeComboIndex;
    private bool _meleeHeavy;
    private float _inspectTimer;
    private float _inspectDuration = 0.78f;
    private float _modeSwitchTimer;
    private float _modeSwitchDuration = 0.42f;
    private float _coinFlipTimer;
    private float _coinFlipDuration = 1.15f;
    private float _revolverSpinTimer;
    private float _revolverSpinDuration = 0.80f;
    private float _pumpTimer;
    private float _pumpDuration = 0.42f;
    private float _dryFireTimer;
    private float _unloadTimer;
    private float _unloadDuration = 0.85f;
    private float _pickupTimer;
    private float _pickupDuration = 0.42f;
    private float _dropTimer;
    private float _dropDuration = 0.34f;
    private float _armorPatTimer;
    private float _armorPatDuration = 0.56f;
    private bool _liveRadioTransmitting;
    private float _radioButtonTimer;
    private bool _liveDisarmed;
    private MicroHidLiveState _liveMicroState = MicroHidLiveState.Standby;
    private float _liveMicroWindUp;

    private bool _isUsingMedical;
    private float _medicalTime;
    private MedicalAnimKind _medicalKind = MedicalAnimKind.Medkit;

    private bool _isAiming;
    private HeldPropKind _equippedProp = HeldPropKind.None;
    private ItemType _equippedItemType = ItemType.None;
    public ItemType DummyGunType { get; set; } = ItemType.GunE11SR;
    public ItemType DummyMeleeType { get; set; } = ItemType.Jailbird;
    public ItemType DummyCustomItemType { get; set; } = ItemType.None;

    // 逐关节阻尼平滑状态（消除僵硬瞬移的核心）
    private bool _hasBlendedPose;
    private BonePoseFrame _blended;

    // 假人演示器
    public DummyActionPreset DummyPreset { get; private set; } = DummyActionPreset.None;
    private float _dummyTimer;
    private int _cycleIndex;
    private float _dummyAutoTriggerCooldown;
    public string? LastCycleAnnouncement { get; private set; }

    public void SetEquippedItem(ItemType itemType, ItemCategory category)
    {
        if (itemType != _equippedItemType)
        {
            _isAiming = false;
            StopMedical();
            _reloadTimer = _unloadTimer = _inspectTimer = _pumpTimer = _dryFireTimer = 0f;
            _shootRecoil = _modeSwitchTimer = _radioButtonTimer = _revolverSpinTimer = _coinFlipTimer = 0f;
            _meleeTimer = 0f;
            // Permit the follow-through after the server consumes a throwable.
            if (itemType != ItemType.None) _throwTimer = 0f;
        }
        _equippedItemType = itemType;
        _equippedProp = ClassifyProp(itemType, category);
        if (_equippedProp != HeldPropKind.Rifle &&
            _equippedProp != HeldPropKind.HeavyGun &&
            _equippedProp != HeldPropKind.Shotgun &&
            _equippedProp != HeldPropKind.Pistol &&
            _equippedProp != HeldPropKind.Disruptor)
        {
            _isAiming = false;
            _reloadTimer = 0f;
            _unloadTimer = 0f;
        }
    }

    public void SetAiming(bool aiming) => _isAiming = aiming;

    public void SetLiveRadioTransmitting(bool transmitting) => _liveRadioTransmitting = transmitting;

    public void SetLiveDisarmed(bool disarmed)
    {
        if (disarmed && !_liveDisarmed) SetDummyPreset(DummyActionPreset.None);
        _liveDisarmed = disarmed;
    }

    internal bool PrecisionAction => _isAiming || _aimBlend > .02f || _reloadTimer > 0f || _throwTimer > 0f || _meleeTimer > 0f ||
        _interactTimer > 0f || _inspectTimer > 0f || _modeSwitchTimer > 0f || _radioButtonTimer > 0f ||
        _coinFlipTimer > 0f || _revolverSpinTimer > 0f || _pumpTimer > 0f || _dryFireTimer > 0f ||
        _unloadTimer > 0f || _pickupTimer > 0f || _dropTimer > 0f || _armorPatTimer > 0f ||
        _isUsingMedical || _shootRecoil > 0f || _liveRadioTransmitting || _liveMicroState != MicroHidLiveState.Standby ||
        (DummyPreset != DummyActionPreset.None && DummyPreset != DummyActionPreset.Idle);
    internal bool HasTransient => PrecisionAction || _landImpact > 0f || _airBlend > 0f;
    internal bool Disarmed => _liveDisarmed;

    public void TriggerRadioClick() => _radioButtonTimer = 0.38f;

    public void TriggerCoinFlip()
    {
        _coinFlipDuration = 1.15f;
        _coinFlipTimer = _coinFlipDuration;
    }

    public void TriggerRevolverSpin()
    {
        _revolverSpinDuration = 0.80f;
        _revolverSpinTimer = _revolverSpinDuration;
    }

    public void TriggerDryFire() => _dryFireTimer = 0.24f;

    public void TriggerUnload()
    {
        _unloadDuration = 0.85f;
        _unloadTimer = _unloadDuration;
    }

    public void TriggerPickup()
    {
        _pickupDuration = 0.42f;
        _pickupTimer = _pickupDuration;
    }

    public void TriggerDrop()
    {
        _dropDuration = 0.34f;
        _dropTimer = _dropDuration;
    }

    public void TriggerArmorPat()
    {
        _armorPatDuration = 0.56f;
        _armorPatTimer = _armorPatDuration;
    }

    public void SetLiveMicroHidState(MicroHidLiveState state, float windUpProgress)
    {
        _liveMicroState = state;
        _liveMicroWindUp = Mathf.Clamp01(windUpProgress);
    }

    public void TriggerModeSwitch()
    {
        _modeSwitchDuration = 0.42f;
        _modeSwitchTimer = _modeSwitchDuration;
    }

    public void TriggerInspect()
    {
        _inspectDuration = 0.78f;
        _inspectTimer = _inspectDuration;
    }

    public void TriggerJump()
    {
        _airBlend = 1f;
        _wasGrounded = false;
    }

    public void TriggerShoot()
    {
        _shootRecoil = 1f;
        _muzzleFlash = 1f;
        if (_equippedProp == HeldPropKind.Shotgun || DummyPreset == DummyActionPreset.Shotgun)
        {
            _pumpDuration = 0.42f;
            _pumpTimer = _pumpDuration;
        }
    }

    public void TriggerReload(float duration = 2.1f)
    {
        _reloadDuration = Mathf.Max(0.8f, duration);
        _reloadTimer = _reloadDuration;
    }

    public void StopReload() => _reloadTimer = 0f;

    public void TriggerMeleeSwing(bool heavy = false)
    {
        _meleeHeavy = heavy;
        _meleeDuration = heavy ? 0.92f : 0.62f;
        _meleeTimer = _meleeDuration;
        _meleeComboIndex = (_meleeComboIndex + 1) % 2;
    }

    public void TriggerThrow(bool fullForce = true)
    {
        _throwDuration = fullForce ? 0.88f : 0.72f;
        _throwTimer = _throwDuration;
    }

    public void StartMedical(ItemType itemType)
    {
        _isUsingMedical = true;
        _medicalTime = 0f;
        _medicalKind = itemType switch
        {
            ItemType.Adrenaline => MedicalAnimKind.Adrenaline,
            ItemType.SCP207 or ItemType.AntiSCP207 or ItemType.SCP1853 => MedicalAnimKind.Drink,
            ItemType.SCP268 or ItemType.SCP1344 => MedicalAnimKind.Headgear,
            ItemType.SCP244a or ItemType.SCP244b => MedicalAnimKind.Canister,
            ItemType.SCP1576 => MedicalAnimKind.Gramophone,
            ItemType.Painkillers or ItemType.SCP500 or ItemType.SCP330 or ItemType.MarshmallowItem => MedicalAnimKind.Pills,
            _ => MedicalAnimKind.Medkit,
        };
    }

    public void StopMedical()
    {
        _isUsingMedical = false;
        _medicalTime = 0f;
    }

    public void TriggerInteract()
    {
        _interactDuration = 0.55f;
        _interactTimer = _interactDuration;
    }

    public void SetDummyPreset(DummyActionPreset preset)
    {
        DummyPreset = preset;
        _dummyTimer = 0f;
        _cycleIndex = 0;
        _dummyAutoTriggerCooldown = 0f;
        _isUsingMedical = false;
        _isAiming = false;
        _reloadTimer = 0f;
        _throwTimer = 0f;
        _interactTimer = 0f;
        _meleeTimer = 0f;
        _inspectTimer = 0f;
        _modeSwitchTimer = 0f;
        _radioButtonTimer = 0f;
        _coinFlipTimer = 0f;
        _revolverSpinTimer = 0f;
        _pumpTimer = 0f;
        _dryFireTimer = 0f;
        _unloadTimer = 0f;
        _pickupTimer = 0f;
        _dropTimer = 0f;
        _armorPatTimer = 0f;
        _shootRecoil = 0f;
        _muzzleFlash = 0f;
        LastCycleAnnouncement = null;
    }

    public static string GetPresetLabel(DummyActionPreset preset) => preset switch
    {
        DummyActionPreset.Idle => "自然持枪待机 (Idle)",
        DummyActionPreset.Walk => "战术行走 (Walk)",
        DummyActionPreset.Sprint => "武装冲刺 (Sprint)",
        DummyActionPreset.Crouch => "战术下蹲 (Crouch)",
        DummyActionPreset.Jump => "跳跃与落地缓冲 (Jump)",
        DummyActionPreset.Gun => "步枪/冲锋枪警戒握持 (Rifle/SMG)",
        DummyActionPreset.HeavyGun => "重机枪低沉双臂端持 (LMG)",
        DummyActionPreset.Shotgun => "霰弹枪射击与泵动上膛 (Shotgun)",
        DummyActionPreset.Pistol => "左轮/手枪持握与转巢炫技 (Pistol/Revolver)",
        DummyActionPreset.Aim => "抵肩精确瞄准 (ADS Aim)",
        DummyActionPreset.Shoot => "连发开枪与后坐力/枪口焰 (Shoot)",
        DummyActionPreset.Reload => "三段战术换弹 (Reload)",
        DummyActionPreset.Melee => "电击棒连斩与突刺 (Jailbird)",
        DummyActionPreset.Scp1509 => "SCP-1509 骨刃弯刀连斩 (SCP-1509)",
        DummyActionPreset.MicroHID => "电磁炮蓄能与发射 (MicroHID)",
        DummyActionPreset.Disruptor => "3-X 粒子瓦解者等离子射击 (Disruptor)",
        DummyActionPreset.Radio => "战术对讲机举麦通话 (Radio)",
        DummyActionPreset.Flash => "闪光弹拔销投掷 (Flashbang)",
        DummyActionPreset.Throw => "高爆雷拔销投掷 (Throw HE)",
        DummyActionPreset.ThrowOrb => "弹力球/灯泡/雪球单手猛掷 (Throw Orb)",
        DummyActionPreset.Med => "医疗包胸前包扎 (Medkit)",
        DummyActionPreset.Adrenaline => "肾上腺素举针扎胸 (Adrenaline)",
        DummyActionPreset.Pills => "SCP-500/止痛药/糖果仰头服药 (Pills)",
        DummyActionPreset.Drink => "可乐/逆可乐/绿汁拧盖畅饮 (Drink)",
        DummyActionPreset.Headgear => "隐身帽/透视镜双手佩戴 (SCP-268/1344)",
        DummyActionPreset.Canister => "冰雾壶双手环抱拧盖放置 (SCP-244)",
        DummyActionPreset.Gramophone => "留声机摇柄上弦通话 (SCP-1576)",
        DummyActionPreset.Lantern => "复古提灯抬臂提拎巡逻 (Lantern)",
        DummyActionPreset.Coin => "拇指弹硬币抬头接住 (Coin Flip)",
        DummyActionPreset.Item => "门禁卡/手持凭证检视 (Keycard/Item)",
        DummyActionPreset.Interact => "刷卡/电梯/柜子/核弹交互 (Interact)",
        DummyActionPreset.Surrender => "缴械/捆绑举手投降 (Surrender)",
        DummyActionPreset.AllCycle => "全物品全动作自动轮播 (All)",
        _ => "跟随真实玩家",
    };

    public BonePoseFrame Evaluate(
        float dt,
        float horizontalSpeed,
        float verticalVelocity,
        bool isGrounded,
        float crouchPercent,
        float lookPitchDeg) => Evaluate(dt,horizontalSpeed,verticalVelocity,isGrounded,crouchPercent,lookPitchDeg,false,null);

    internal BonePoseFrame Evaluate(
        float dt,
        float horizontalSpeed,
        float verticalVelocity,
        bool isGrounded,
        float crouchPercent,
        float lookPitchDeg,
        bool compact,
        bool? sprinting=null)
    {
        _time += dt;
        LastCycleAnnouncement = null;

        DummyActionPreset activeDummy = DummyPreset;
        if (DummyPreset == DummyActionPreset.AllCycle)
        {
            _dummyTimer += dt;
            int idx = (int)(_dummyTimer / 3.0f) % CycleOrder.Length;
            if (idx != _cycleIndex)
            {
                _cycleIndex = idx;
                _dummyAutoTriggerCooldown = 0f;
                LastCycleAnnouncement = GetPresetLabel(CycleOrder[_cycleIndex]);
            }
            activeDummy = CycleOrder[_cycleIndex];
        }

        HeldPropKind prop = _equippedProp;
        ItemType itemType = _equippedItemType;
        bool aiming = _isAiming;
        bool usingMed = _isUsingMedical;
        bool radioTalking = _liveRadioTransmitting;
        bool disarmed = _liveDisarmed;
        MicroHidLiveState microState = _liveMicroState;
        float microWindUp = _liveMicroWindUp;
        float syntheticJumpY = 0f;

        if (activeDummy != DummyActionPreset.None)
        {
            ApplyDummySimulation(activeDummy, dt,
                ref horizontalSpeed, ref verticalVelocity, ref isGrounded,
                ref crouchPercent, ref prop, ref itemType, ref aiming, ref usingMed,
                ref radioTalking, ref disarmed, ref microState, ref microWindUp, out syntheticJumpY);
        }

        // 衰减瞬态计时器
        _shootRecoil = Mathf.MoveTowards(_shootRecoil, 0f, dt * 5.5f);
        _muzzleFlash = Mathf.MoveTowards(_muzzleFlash, 0f, dt * 15f);
        if (_reloadTimer > 0f) _reloadTimer = Mathf.Max(0f, _reloadTimer - dt);
        if (_throwTimer > 0f) _throwTimer = Mathf.Max(0f, _throwTimer - dt);
        if (_meleeTimer > 0f) _meleeTimer = Mathf.Max(0f, _meleeTimer - dt);
        if (_interactTimer > 0f) _interactTimer = Mathf.Max(0f, _interactTimer - dt);
        if (_inspectTimer > 0f) _inspectTimer = Mathf.Max(0f, _inspectTimer - dt);
        if (_modeSwitchTimer > 0f) _modeSwitchTimer = Mathf.Max(0f, _modeSwitchTimer - dt);
        if (_radioButtonTimer > 0f) _radioButtonTimer = Mathf.Max(0f, _radioButtonTimer - dt);
        if (_coinFlipTimer > 0f) _coinFlipTimer = Mathf.Max(0f, _coinFlipTimer - dt);
        if (_revolverSpinTimer > 0f) _revolverSpinTimer = Mathf.Max(0f, _revolverSpinTimer - dt);
        if (_pumpTimer > 0f) _pumpTimer = Mathf.Max(0f, _pumpTimer - dt);
        if (_dryFireTimer > 0f) _dryFireTimer = Mathf.Max(0f, _dryFireTimer - dt);
        if (_unloadTimer > 0f) _unloadTimer = Mathf.Max(0f, _unloadTimer - dt);
        if (_pickupTimer > 0f) _pickupTimer = Mathf.Max(0f, _pickupTimer - dt);
        if (_dropTimer > 0f) _dropTimer = Mathf.Max(0f, _dropTimer - dt);
        if (_armorPatTimer > 0f) _armorPatTimer = Mathf.Max(0f, _armorPatTimer - dt);
        if (usingMed) _medicalTime += dt;

        // 落地缓冲与滞空平滑
        if (!_wasGrounded && isGrounded)
            _landImpact = 1f;
        _wasGrounded = isGrounded;
        _landImpact = Mathf.MoveTowards(_landImpact, 0f, dt * 3.8f);
        _airBlend = Mathf.MoveTowards(_airBlend, isGrounded ? 0f : 1f, dt * 9f);

        _smoothedCrouch = Mathf.Lerp(_smoothedCrouch, Mathf.Clamp01(crouchPercent), Mathf.Clamp01(dt * 10f));
        _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, Mathf.Min(horizontalSpeed, 8.2f), Mathf.Clamp01(dt * 10f));
        _aimBlend = Mathf.MoveTowards(_aimBlend, aiming ? 1f : 0f, dt * 7.5f);

        float moveWeight = Mathf.Clamp01(_smoothedSpeed / 3.2f) * (1f - _airBlend * 0.78f);
        if (sprinting.HasValue && activeDummy == DummyActionPreset.None)
        {
            if (sprinting.Value && _smoothedCrouch < 0.2f) _sprintHold = 0.22f;
            else if (isGrounded) _sprintHold = Mathf.Max(0f, _sprintHold - dt);
        }
        else _sprintHold = 0f;
        float sprintWeight = sprinting.HasValue && activeDummy == DummyActionPreset.None
            ? (_sprintHold > 0f && _smoothedCrouch < 0.2f ? 1f : 0f)
            : Mathf.Clamp01((_smoothedSpeed - 4.3f) / 2.2f) * (1f - _smoothedCrouch);

        if (moveWeight > 0.02f)
        {
            float freq = Mathf.Lerp(5.4f, 10.6f, sprintWeight);
            _gaitPhase += dt * freq;
        }
        else
        {
            // 停步时平滑归零步态相位
            _gaitPhase = Mathf.Lerp(_gaitPhase, Mathf.Round(_gaitPhase / Mathf.PI) * Mathf.PI, Mathf.Clamp01(dt * 5f));
        }

        // In compact crowd/far locomotion without active combat actions, hold
        // armed upper-body joints steady (suppress sub-visible breath/bob/idle
        // sway and jump torso jolts; landing compression lives on the pelvis).
        bool steady = compact && prop != HeldPropKind.None && !PrecisionAction;
        float sinG = Mathf.Sin(_gaitPhase);
        float cosG = Mathf.Cos(_gaitPhase);
        float breath = steady ? 0f : Mathf.Sin(_time * 1.85f);
        float weightShift = steady ? 0f : Mathf.Sin(_time * 0.85f) * (1f - moveWeight);
        float idleScanYaw = activeDummy == DummyActionPreset.Idle ? Mathf.Sin(_time * 0.65f) * 14f : 0f;

        // ========================= 1. 骨盆 & 躯干 & 头部（带自然战斗站姿，不再直挺僵硬） =========================
        float idleWeight = steady ? 0f : (1f - moveWeight) * (1f - _smoothedCrouch) * (1f - _airBlend);
        float gaitSway = steady ? 0f : moveWeight;
        float bobY = (Mathf.Abs(sinG) - 0.5f) * Mathf.Lerp(0.042f, 0.075f, sprintWeight) * moveWeight;
        float crouchDrop = _smoothedCrouch * 0.34f;
        float landDrop = Mathf.Sin(_landImpact * Mathf.PI) * 0.14f;

        float torsoImpact = steady ? 0f : _landImpact;
        BonePoseFrame target = new()
        {
            ActiveProp = prop,
            ActiveItemType = itemType,
            MuzzleFlash01 = _muzzleFlash,
            MuzzleFlashIsEnergy = prop == HeldPropKind.Disruptor || prop == HeldPropKind.MicroHID,
            PelvisOffset = new Vector3(
                weightShift * 0.018f,
                bobY - crouchDrop - landDrop + syntheticJumpY - idleWeight * 0.022f,
                -_smoothedCrouch * 0.05f),
            PelvisEuler = new Vector3(
                _smoothedCrouch * 10f + torsoImpact * 10f,
                idleWeight * 10f + sinG * 5.5f * gaitSway + weightShift * 2.5f,
                cosG * 2.2f * gaitSway + weightShift * 1.4f),
            TorsoEuler = new Vector3(
                breath * 1.5f + _smoothedCrouch * 12f - _shootRecoil * 4.5f + torsoImpact * 6f,
                -idleWeight * 8f - sinG * 6.5f * gaitSway + _aimBlend * 16f,
                -weightShift * 1.2f),
            HeadEuler = new Vector3(
                Mathf.Clamp(lookPitchDeg, -58f, 58f) - _smoothedCrouch * 11f - _shootRecoil * 2.2f + breath * 0.8f,
                -_aimBlend * 12f + idleScanYaw,
                _aimBlend * 5f + weightShift * 1.2f),
        };

        // ========================= 2. 下肢（挺直大步幅跑动 + 自然微曲膝站姿 + 跳跃/下蹲） =========================
        float stride = Mathf.Lerp(32f, 58f, sprintWeight) * (1f - _smoothedCrouch * 0.45f);
        float lLegFwd = -sinG * stride * moveWeight;
        float rLegFwd = sinG * stride * moveWeight;

        float lKneeWalk = Mathf.Max(0f, -cosG) * Mathf.Lerp(34f, 62f, sprintWeight) * moveWeight;
        float rKneeWalk = Mathf.Max(0f, cosG) * Mathf.Lerp(34f, 62f, sprintWeight) * moveWeight;

        // 待机时双腿呈自然微弓战术步（左脚微前、右脚微后、双膝微松 8°~12° 告别木头人！）
        float idleThighL = -idleWeight * 7f;
        float idleKneeL = idleWeight * 12f;
        float idleThighR = idleWeight * 6f;
        float idleKneeR = idleWeight * 10f;

        float crouchThigh = -_smoothedCrouch * 52f;
        float crouchKnee = _smoothedCrouch * 88f;
        float landKnee = Mathf.Sin(_landImpact * Mathf.PI) * 36f;
        float airThighL = -_airBlend * (30f + Mathf.Clamp(verticalVelocity * 3f, -10f, 18f));
        float airThighR = -_airBlend * (14f + Mathf.Clamp(verticalVelocity * 2f, -10f, 12f));
        float airKneeL = _airBlend * 66f;
        float airKneeR = _airBlend * 38f;

        target.LeftThighEuler = new Vector3(idleThighL + lLegFwd + crouchThigh + airThighL - landKnee * 0.45f, -5f, -3f);
        target.LeftShinEuler = new Vector3(Mathf.Clamp(idleKneeL + lKneeWalk + crouchKnee + airKneeL + landKnee, 0f, 118f), 0f, 0f);
        target.RightThighEuler = new Vector3(idleThighR + rLegFwd + crouchThigh + airThighR - landKnee * 0.45f, 6f, 3f);
        target.RightShinEuler = new Vector3(Mathf.Clamp(idleKneeR + rKneeWalk + crouchKnee + airKneeR + landKnee, 0f, 118f), 0f, 0f);

        // ========================= 3. 上肢默认（自然微外展 12° 避开腰包/冷罐 + 舒展微曲肘摆臂） =========================
        float armSwing = Mathf.Lerp(22f, 44f, sprintWeight) * moveWeight;
        float baseElbowBend = Mathf.Lerp(18f, 62f, sprintWeight) + moveWeight * 14f;

        target.LeftUpperArmEuler = new Vector3(sinG * armSwing - _airBlend * 28f + breath * 1.5f, 4f, -12f - _airBlend * 16f);
        target.LeftForearmEuler = new Vector3(-baseElbowBend - Mathf.Max(0f, -sinG) * 24f * moveWeight - _airBlend * 20f, 6f, 0f);
        target.RightUpperArmEuler = new Vector3(-sinG * armSwing - _airBlend * 28f + breath * 1.5f, -4f, 12f + _airBlend * 16f);
        target.RightForearmEuler = new Vector3(-baseElbowBend - Mathf.Max(0f, sinG) * 24f * moveWeight - _airBlend * 20f, -6f, 0f);
        target.HandPropLocalPos = new Vector3(0f, -0.315f, 0.04f);
        target.HandPropLocalEuler = Vector3.zero;

        // ========================= 4. 手持武器 / 枪械 / 特殊装备 / 近战 / 道具常态姿态（全枪械采用两骨解析 IK，双手严丝合缝闭合在握把与护木上！） =========================
        float aimPitch = Mathf.Clamp(lookPitchDeg * 0.68f, -42f, 42f);
        float recoilUp = _shootRecoil * 10f;
        float recoilKickZ = _shootRecoil * 0.042f;
        float idleSway = breath * 0.008f * (1f - _aimBlend * 0.7f);

        if (prop == HeldPropKind.Rifle)
        {
            if (sprintWeight > 0.55f && _aimBlend < 0.2f && _shootRecoil < 0.05f)
            {
                float sprintBob = steady ? 0f : sinG * .018f;
                ApplyTwoHandWeaponIK(
                    ref target,
                    torsoBladeYaw: 18f,
                    gunPitch: 10f + (steady ? 0f : cosG * 3f),
                    gunYaw: -46f,
                    rightGripBody: new Vector3(0.17f, 0.21f + sprintBob, 0.33f),
                    foregripGunOffset: new Vector3(0f, 0.035f, 0.24f));
            }
            else
            {
                float bladeYaw = Mathf.Lerp(22f, 26f, _aimBlend);
                float gunYaw = Mathf.Lerp(-16f, 0f, _aimBlend);
                float gunPitch = aimPitch + Mathf.Lerp(5f, 0f, _aimBlend) - recoilUp;
                Vector3 rGrip = Vector3.Lerp(
                    new Vector3(0.14f, 0.25f + idleSway, 0.34f - recoilKickZ),
                    new Vector3(0.101f, 0.35f + idleSway * 0.4f, 0.34f - recoilKickZ),
                    _aimBlend);
                ApplyTwoHandWeaponIK(
                    ref target,
                    torsoBladeYaw: bladeYaw,
                    gunPitch: gunPitch,
                    gunYaw: gunYaw,
                    rightGripBody: rGrip,
                    foregripGunOffset: new Vector3(0f, 0.054f, 0.222f));
            }
        }
        else if (prop == HeldPropKind.Disruptor)
        {
            // 3-X 粒子瓦解者：高能科幻炮侧身抵肩两骨 IK（双手紧握，支持模式切换左手拨片）
            float heavyKick = _shootRecoil * 14f;
            float heavyBack = _shootRecoil * 0.055f;
            float modeSw = _modeSwitchTimer > 0f ? Mathf.Sin((1f - _modeSwitchTimer / _modeSwitchDuration) * Mathf.PI) : 0f;
            target.TorsoEuler.x -= heavyKick * 0.25f;
            ApplyTwoHandWeaponIK(
                ref target,
                torsoBladeYaw: 26f,
                gunPitch: aimPitch - heavyKick,
                gunYaw: Mathf.Lerp(-10f, 0f, _aimBlend),
                rightGripBody: Vector3.Lerp(
                    new Vector3(0.14f, 0.26f + idleSway, 0.34f - heavyBack),
                    new Vector3(0.12f, 0.32f, 0.34f - heavyBack),
                    _aimBlend),
                foregripGunOffset: new Vector3(-modeSw * 0.05f, 0.035f + modeSw * 0.04f, 0.23f - modeSw * 0.07f));
        }
        else if (prop == HeldPropKind.HeavyGun)
        {
            // 重机枪（Logicer / FR-MG-0）：低沉重装两骨 IK 稳端
            float lmgKick = _shootRecoil * 11f;
            float lmgBack = _shootRecoil * 0.048f;
            ApplyTwoHandWeaponIK(
                ref target,
                torsoBladeYaw: 24f,
                gunPitch: aimPitch + Mathf.Lerp(4f, 0f, _aimBlend) - lmgKick,
                gunYaw: Mathf.Lerp(-14f, -2f, _aimBlend),
                rightGripBody: Vector3.Lerp(
                    new Vector3(0.17f, 0.18f + idleSway, 0.34f - lmgBack),
                    new Vector3(0.14f, 0.27f, 0.34f - lmgBack),
                    _aimBlend),
                foregripGunOffset: new Vector3(0f, 0.045f, 0.245f));
        }
        else if (prop == HeldPropKind.Shotgun)
        {
            // 泵动霰弹枪：两骨 IK 锁死枪身 + 开枪后左手沿枪管轴向后拉泵动再推回上膛！
            float pump = _pumpTimer > 0f ? Mathf.Sin((1f - _pumpTimer / _pumpDuration) * Mathf.PI) : 0f;
            float sgKick = _shootRecoil * 15f;
            float sgBack = _shootRecoil * 0.058f;
            ApplyTwoHandWeaponIK(
                ref target,
                torsoBladeYaw: Mathf.Lerp(22f, 26f, _aimBlend),
                gunPitch: aimPitch - sgKick - pump * 5f,
                gunYaw: Mathf.Lerp(-14f, 0f, _aimBlend),
                rightGripBody: Vector3.Lerp(
                    new Vector3(0.14f, 0.25f + idleSway, 0.34f - sgBack),
                    new Vector3(0.12f, 0.32f, 0.34f - sgBack),
                    _aimBlend),
                foregripGunOffset: new Vector3(0f, 0.032f, 0.245f - pump * 0.095f));
        }
        else if (prop == HeldPropKind.MicroHID)
        {
            // 电磁炮 MicroHID：重型低姿两骨 IK（右手后握把 + 左手精准抓前端提把 + 蓄能高频震颤）
            bool charging = microState == MicroHidLiveState.Charging;
            bool firing = microState == MicroHidLiveState.Firing;
            float tremor = (charging ? (0.4f + microWindUp * 0.6f) * 0.012f : (firing ? 0.022f : 0f)) * Mathf.Sin(_time * 44f);
            float brace = firing ? 1f : (charging ? 0.45f + microWindUp * 0.45f : 0f);

            target.PelvisOffset.y -= brace * 0.075f;
            target.TorsoEuler.x += brace * 8f - (firing ? 11f : 0f);
            target.LeftThighEuler.x -= brace * 14f;
            target.LeftShinEuler.x += brace * 24f;
            target.RightThighEuler.x += brace * 8f;
            target.RightShinEuler.x += brace * 16f;

            ApplyTwoHandWeaponIK(
                ref target,
                torsoBladeYaw: 24f,
                gunPitch: aimPitch * 0.55f + 5f - brace * 7f,
                gunYaw: -12f,
                rightGripBody: new Vector3(0.18f + tremor, 0.13f - brace * 0.02f, 0.30f - brace * 0.03f),
                foregripGunOffset: new Vector3(0f, 0.095f, 0.265f));

            if (firing)
                target.MuzzleFlash01 = Mathf.Max(target.MuzzleFlash01, 0.85f + 0.15f * Mathf.Sin(_time * 36f));
            else if (charging && microWindUp > 0.25f)
                target.MuzzleFlash01 = Mathf.Max(target.MuzzleFlash01, microWindUp * 0.55f);
        }
        else if (prop == HeldPropKind.Radio)
        {
            // 战术对讲机：外展抬手贴近下颌通话，不穿胸甲与面罩
            float talk = radioTalking ? 1f : 0f;
            float talkBob = radioTalking ? Mathf.Sin(_time * 7.5f) * 2.2f : 0f;
            float click = _radioButtonTimer > 0f ? Mathf.Sin((_radioButtonTimer / 0.38f) * Mathf.PI) : 0f;

            target.HeadEuler.x += talk * 6f + talkBob * 0.7f;
            target.HeadEuler.z -= talk * 5f;
            Vector3 grip = Vector3.Lerp(new Vector3(.159f,-.061f,.283f),
                new Vector3(.175f,.182f+talkBob*.002f,.19f),talk);
            grip.y+=.012f*click;
            TwoBoneArmIK.Solve(RightShoulderLocal,grip,RightElbowPoleLocal,
                out target.RightUpperArmEuler,out target.RightForearmEuler);
            target.LeftUpperArmEuler = new Vector3(-6f,10f,-12f);
            target.LeftForearmEuler = new Vector3(-24f,10f,0f);
            target.HandPropLocalPos = new Vector3(0,-TwoBoneArmIK.ForearmLength,0);
        }
        else if (prop == HeldPropKind.Pistol)
        {
            // 手枪 / 左轮：标准等腰三角双手闭合握枪（两骨 IK 让左手严严实实叠包在右手握把上！）
            float pKick = _shootRecoil * 14f;
            float pBack = _shootRecoil * 0.036f;
            ApplyTwoHandWeaponIK(
                ref target,
                torsoBladeYaw: Mathf.Lerp(8f, 10f, _aimBlend),
                gunPitch: aimPitch - pKick,
                gunYaw: 0f,
                rightGripBody: Vector3.Lerp(
                    new Vector3(0.04f, 0.27f + idleSway, 0.47f - pBack),
                    new Vector3(0.03f, 0.34f, 0.51f - pBack),
                    _aimBlend),
                foregripGunOffset: new Vector3(-0.028f, -0.012f, 0.016f));
        }
        else if (prop == HeldPropKind.Scp1509)
        {
            // SCP-1509 骨刃弯刀：剑士侧身斜刃戒备姿（右臂外展斜举刀刃，左臂胸前护身）
            target.TorsoEuler.y += 22f;
            target.HeadEuler.y -= 18f;
            target.RightUpperArmEuler = new Vector3(-42f + breath * 2.4f + aimPitch * 0.4f, -24f, 26f);
            target.RightForearmEuler = new Vector3(-48f - breath * 2f, -16f, 0f);
            target.LeftUpperArmEuler = new Vector3(-38f + breath * 1.5f, 28f, -16f);
            target.LeftForearmEuler = new Vector3(-74f, 28f, 0f);
            target.HandPropLocalPos = new Vector3(0f, -0.310f, 0.06f);
            target.HandPropLocalEuler = new Vector3(62f, 0f, -12f);

            if (_inspectTimer > 0f && _meleeTimer <= 0f)
            {
                float u = Mathf.Sin((1f - _inspectTimer / _inspectDuration) * Mathf.PI);
                target.RightUpperArmEuler = Vector3.Lerp(target.RightUpperArmEuler, new Vector3(-86f, -30f, 18f), u);
                target.RightForearmEuler = Vector3.Lerp(target.RightForearmEuler, new Vector3(-68f, -34f, 0f), u);
                target.HeadEuler.x -= 8f * u;
            }
        }
        else if (prop == HeldPropKind.Melee)
        {
            // 电击棒近战持械战斗警戒姿（沉肩侧身、右臂斜举武器、左臂前护）
            target.TorsoEuler.y += 16f;
            target.HeadEuler.y -= 14f;
            target.RightUpperArmEuler = new Vector3(-48f + breath * 2.5f + aimPitch * 0.4f, -18f, 20f);
            target.RightForearmEuler = new Vector3(-56f - breath * 2f, -12f, 0f);
            target.LeftUpperArmEuler = new Vector3(-34f + breath * 1.5f, 24f, -14f);
            target.LeftForearmEuler = new Vector3(-68f, 26f, 0f);
            target.HandPropLocalPos = new Vector3(0f, -0.310f, 0.06f);
            target.HandPropLocalEuler = new Vector3(68f, 0f, 0f);
        }
        else if (prop == HeldPropKind.Grenade)
        {
            // 闪光弹 / 高爆雷：胸前外展净空双手待拔销警戒姿态
            target.RightUpperArmEuler = new Vector3(-44f + aimPitch * 0.4f + breath * 1.5f, -10f, 16f);
            target.RightForearmEuler = new Vector3(-68f, -18f, 0f);
            target.LeftUpperArmEuler = new Vector3(-42f, 14f, -16f);
            target.LeftForearmEuler = new Vector3(-64f, 22f, 0f);
            target.HandPropLocalPos = new Vector3(0f, -0.310f, 0.05f);
        }
        else if (prop == HeldPropKind.ThrowOrb)
        {
            // 弹力球 SCP-018 / 幽灵灯泡 SCP-2176 / 雪球 / 煤炭：右手单手微抬托球，左手自然垂摆平衡
            target.RightUpperArmEuler = new Vector3(-40f + aimPitch * 0.45f + breath * 1.8f, -8f, 18f);
            target.RightForearmEuler = new Vector3(-56f - breath * 1.5f, -14f, 0f);
            target.HandPropLocalPos = new Vector3(0f, -0.310f, 0.05f);
        }
        else if (prop == HeldPropKind.Medkit)
        {
            // 医疗包：双手胸前托急救箱
            target.RightUpperArmEuler = new Vector3(-42f + breath * 1.5f, -10f, 18f);
            target.RightForearmEuler = new Vector3(-62f, -20f, 0f);
            target.LeftUpperArmEuler = new Vector3(-38f, 12f, -18f);
            target.LeftForearmEuler = new Vector3(-58f, 22f, 0f);
            target.HandPropLocalPos = new Vector3(-0.02f, -0.305f, 0.05f);
            target.HandPropLocalEuler = new Vector3(25f, 0f, 0f);
        }
        else if (prop == HeldPropKind.Syringe)
        {
            // 肾上腺素：右手反握针管胸侧待扎
            target.RightUpperArmEuler = new Vector3(-46f + breath * 1.6f, -12f, 18f);
            target.RightForearmEuler = new Vector3(-72f, -16f, 0f);
            target.HandPropLocalPos = new Vector3(0f, -0.310f, 0.05f);
            target.HandPropLocalEuler = new Vector3(25f, 0f, 0f);
        }
        else if (prop == HeldPropKind.Pills || prop == HeldPropKind.Drink)
        {
            // 药瓶 / 糖果 / 可乐 / 逆可乐 / 绿汁：右手斜提瓶身、左手自然微护
            target.RightUpperArmEuler = new Vector3(-40f + breath * 1.6f, -8f, 16f);
            target.RightForearmEuler = new Vector3(-60f, -14f, 0f);
            target.LeftUpperArmEuler = new Vector3(-20f, 10f, -14f);
            target.LeftForearmEuler = new Vector3(-36f, 14f, 0f);
            target.HandPropLocalPos = new Vector3(0f, -0.310f, 0.05f);
            target.HandPropLocalEuler = new Vector3(16f, 0f, 0f);
        }
        else if (prop == HeldPropKind.Headgear)
        {
            // 隐身帽 SCP-268 / 透视眼镜 SCP-1344：双手胸前轻托待佩戴
            target.RightUpperArmEuler = new Vector3(-44f + breath * 1.5f, -12f, 18f);
            target.RightForearmEuler = new Vector3(-66f, -20f, 0f);
            target.LeftUpperArmEuler = new Vector3(-42f + breath * 1.5f, 12f, -18f);
            target.LeftForearmEuler = new Vector3(-64f, 20f, 0f);
            target.HandPropLocalPos = new Vector3(-0.02f, -0.305f, 0.05f);
        }
        else if (prop == HeldPropKind.Canister)
        {
            // 冰雾壶 SCP-244a/b：重罐双手胸腹前稳抱
            target.RightUpperArmEuler = new Vector3(-32f + breath * 1.2f, -10f, 22f);
            target.RightForearmEuler = new Vector3(-76f, -24f, 0f);
            target.LeftUpperArmEuler = new Vector3(-32f + breath * 1.2f, 10f, -22f);
            target.LeftForearmEuler = new Vector3(-76f, 24f, 0f);
            target.HandPropLocalPos = new Vector3(-0.05f, -0.300f, 0.06f);
        }
        else if (prop == HeldPropKind.Gramophone)
        {
            // 留声机 SCP-1576：右手托底箱、左手轻搭摇柄
            target.RightUpperArmEuler = new Vector3(-34f + breath * 1.3f, -10f, 20f);
            target.RightForearmEuler = new Vector3(-78f, -22f, 0f);
            target.LeftUpperArmEuler = new Vector3(-44f + breath * 1.3f, 14f, -18f);
            target.LeftForearmEuler = new Vector3(-66f, 26f, 0f);
            target.HandPropLocalPos = new Vector3(-0.04f, -0.300f, 0.06f);
        }
        else if (prop == HeldPropKind.Lantern)
        {
            // 复古提灯：右臂高提灯环前照，行走时随步频产生自然摆动！
            float sway = steady ? 0f : sinG * 10f * moveWeight + breath * 1.8f;
            float click = _radioButtonTimer > 0f ? Mathf.Sin((_radioButtonTimer / 0.38f) * Mathf.PI) : 0f;
            target.RightUpperArmEuler = new Vector3(-74f + aimPitch * 0.45f + sway * 0.5f - click * 6f, -6f, 16f);
            target.RightForearmEuler = new Vector3(-34f - sway * 0.6f - click * 10f, -8f, 0f);
            target.HandPropLocalPos = new Vector3(0f, -0.310f, 0.06f);
            target.HandPropLocalEuler = new Vector3(68f - sway * 0.5f, 0f, 0f);
        }
        else if (prop == HeldPropKind.Coin)
        {
            // 硬币：右手前托、拇指蓄势待弹
            target.RightUpperArmEuler = new Vector3(-42f + breath * 1.6f, -10f, 14f);
            target.RightForearmEuler = new Vector3(-62f, -16f, 0f);
            target.HandPropLocalPos = new Vector3(0f, -0.310f, 0.05f);
            target.HandPropLocalEuler = new Vector3(72f, 0f, 0f);
        }
        else if (prop == HeldPropKind.Keycard || prop == HeldPropKind.Flashlight)
        {
            float click = _radioButtonTimer > 0f ? Mathf.Sin((_radioButtonTimer / 0.38f) * Mathf.PI) : 0f;
            target.RightUpperArmEuler = new Vector3(-44f + aimPitch * 0.55f + breath * 1.5f - click * 5f, -8f, 14f);
            target.RightForearmEuler = new Vector3(-46f - click * 12f, -10f, 0f);
            target.HandPropLocalPos = new Vector3(0f, -0.310f, 0.05f);
            target.HandPropLocalEuler = new Vector3(82f, 0f, 0f);
        }

        // ========================= 5. 高优先级覆盖动作（近战 / 换弹 / 退弹 / 投掷 / 用药&饮品&SCP使用 / 弹硬币 / 转左轮 / 检视 / 交互 / 拾取 / 投降） =========================

        // 5a. 左轮炫技转弹巢 + 空仓干击微抖
        if (_revolverSpinTimer > 0f && prop == HeldPropKind.Pistol)
        {
            float p = 1f - (_revolverSpinTimer / _revolverSpinDuration);
            float spin = Mathf.Sin(p * Mathf.PI);
            target.RightUpperArmEuler = new Vector3(-62f - spin * 18f, -10f, 18f + spin * 10f);
            target.RightForearmEuler = new Vector3(-44f - spin * 28f, -16f, Mathf.Sin(p * Mathf.PI * 4f) * 34f);
            target.WeaponWorldPitchOffset = -p * 360f;
        }
        if (_dryFireTimer > 0f)
        {
            float d = Mathf.Sin((_dryFireTimer / 0.24f) * Mathf.PI);
            target.RightForearmEuler.x -= d * 10f;
            target.WeaponWorldPitchOffset -= d * 8f;
            target.HeadEuler.z += d * 6f;
        }

        // 5a2. 退弹动作（左手下探抽走弹匣）
        if (_unloadTimer > 0f && _reloadTimer <= 0f)
        {
            float p = 1f - (_unloadTimer / _unloadDuration);
            float u = Mathf.Sin(p * Mathf.PI);
            target.RightUpperArmEuler = new Vector3(-42f, -6f, 20f);
            target.RightForearmEuler = new Vector3(-64f, -20f, 0f);
            target.WeaponWorldPitchOffset = -16f * u;
            target.WeaponWorldYawOffset = -26f * u;
            target.LeftUpperArmEuler = Vector3.Lerp(new Vector3(-56f, 20f, -16f), new Vector3(12f, -12f, -24f), u);
            target.LeftForearmEuler = Vector3.Lerp(new Vector3(-48f, 36f, 0f), new Vector3(-78f, 16f, 0f), u);
        }

        // 5a. 近战武器连斩 / 蓄力重击突刺
        if (_meleeTimer > 0f)
        {
            float p = 1f - (_meleeTimer / _meleeDuration);
            if (_meleeHeavy)
            {
                // 重击：双臂后拉蓄力压重心 -> 躯干爆发前冲猛刺
                if (p < 0.45f)
                {
                    float u = Mathf.SmoothStep(0f, 1f, p / 0.45f);
                    target.PelvisOffset.y -= u * 0.09f;
                    target.TorsoEuler.y += Mathf.Lerp(16f, 46f, u);
                    target.TorsoEuler.x += Mathf.Lerp(0f, 12f, u);
                    target.RightUpperArmEuler = Vector3.Lerp(new Vector3(-48f, -18f, 20f), new Vector3(-115f, -42f, 45f), u);
                    target.RightForearmEuler = Vector3.Lerp(new Vector3(-56f, -12f, 0f), new Vector3(-92f, -20f, 0f), u);
                    target.LeftUpperArmEuler = Vector3.Lerp(new Vector3(-34f, 24f, -14f), new Vector3(-58f, 16f, -24f), u);
                }
                else
                {
                    float u = Mathf.SmoothStep(0f, 1f, (p - 0.45f) / 0.55f);
                    float snap = Mathf.Sin(Mathf.Min(1f, u * 1.4f) * Mathf.PI * 0.5f);
                    target.TorsoEuler.y += Mathf.Lerp(46f, -32f, snap);
                    target.TorsoEuler.x += Mathf.Lerp(12f, 22f, snap);
                    target.RightUpperArmEuler = Vector3.Lerp(new Vector3(-115f, -42f, 45f), new Vector3(-78f, 12f, 6f), snap);
                    target.RightForearmEuler = Vector3.Lerp(new Vector3(-92f, -20f, 0f), new Vector3(-8f, 0f, 0f), snap);
                    target.LeftUpperArmEuler = Vector3.Lerp(new Vector3(-58f, 16f, -24f), new Vector3(18f, -12f, -24f), snap);
                }
            }
            else
            {
                // 轻击连斩（交替右斜劈 / 左反手横斩，腰肩手依次爆发）
                bool forehand = _meleeComboIndex == 0;
                if (p < 0.34f)
                {
                    float u = Mathf.SmoothStep(0f, 1f, p / 0.34f);
                    target.TorsoEuler.y += forehand ? Mathf.Lerp(10f, 42f, u) : Mathf.Lerp(10f, -34f, u);
                    target.RightUpperArmEuler = forehand
                        ? Vector3.Lerp(new Vector3(-48f, -18f, 20f), new Vector3(-124f, -36f, 52f), u)
                        : Vector3.Lerp(new Vector3(-48f, -18f, 20f), new Vector3(-68f, 44f, -24f), u);
                    target.RightForearmEuler = Vector3.Lerp(new Vector3(-56f, -12f, 0f), new Vector3(-64f, -16f, 0f), u);
                }
                else
                {
                    float u = Mathf.SmoothStep(0f, 1f, (p - 0.34f) / 0.66f);
                    target.TorsoEuler.y += forehand ? Mathf.Lerp(42f, -36f, u) : Mathf.Lerp(-34f, 38f, u);
                    target.TorsoEuler.x += Mathf.Sin(u * Mathf.PI) * 14f;
                    target.RightUpperArmEuler = forehand
                        ? Vector3.Lerp(new Vector3(-124f, -36f, 52f), new Vector3(-12f, 38f, -22f), u)
                        : Vector3.Lerp(new Vector3(-68f, 44f, -24f), new Vector3(-92f, -42f, 48f), u);
                    target.RightForearmEuler = Vector3.Lerp(new Vector3(-64f, -16f, 0f), new Vector3(-18f, 10f, 0f), u);
                    target.LeftUpperArmEuler = Vector3.Lerp(new Vector3(-34f, 24f, -14f), new Vector3(14f, -10f, -22f), u);
                }
            }
        }

        // Return the support hand to the same point after pulling a magazine from the belt.
        if (_reloadTimer > 0f && IsFirearm(prop))
        {
            float p = 1f - (_reloadTimer / _reloadDuration);
            float lift = Mathf.SmoothStep(0f,1f,p/.18f) * (1f-Mathf.SmoothStep(0f,1f,(p-.83f)/.17f));
            float reach = Mathf.SmoothStep(0f,1f,(p-.14f)/.22f) * (1f-Mathf.SmoothStep(0f,1f,(p-.42f)/.25f));
            float rack = Mathf.Sin(Mathf.PI * Mathf.Clamp01((p-.68f)/.22f));
            target.TorsoEuler.y -= 12f*lift;
            target.HeadEuler.x += 13f*lift;
            target.HeadEuler.y += 6f*lift;
            target.WeaponWorldPitchOffset = Mathf.Lerp(target.WeaponWorldPitchOffset,-13f-4f*rack,lift);
            target.WeaponWorldYawOffset = Mathf.Lerp(target.WeaponWorldYawOffset,-31f,lift);
            var grip = new Vector3(.077f,.043f+.027f*lift,.323f-.033f*lift);
            var weapon = Quaternion.Euler(target.WeaponWorldPitchOffset,target.WeaponWorldYawOffset,0);
            var mag = grip+weapon * (prop==HeldPropKind.Pistol ? new Vector3(-.045f,-.066f,.012f)
                           : new Vector3(-.036f,-.072f+.115f*rack,.100f-.088f*rack));
            var inv = Quaternion.Inverse(Quaternion.Euler(target.PelvisEuler+target.TorsoEuler));
            var belt = new Vector3(-.118f,-.185f,.185f);
            TwoBoneArmIK.Solve(RightShoulderLocal,inv*grip,RightElbowPoleLocal,
                     out target.RightUpperArmEuler,out target.RightForearmEuler);
            TwoBoneArmIK.Solve(LeftShoulderLocal,Vector3.Lerp(inv*mag,belt,reach),LeftElbowPoleLocal,
                     out target.LeftUpperArmEuler,out target.LeftForearmEuler);
        }

        // 5c. 投掷动作：区分「手雷/闪光弹拔销投掷」与「弹力球/灯泡/雪球直接侧身猛掷」
        if (_throwTimer > 0f)
        {
            float p = 1f - (_throwTimer / _throwDuration);
            bool needsPinPull = prop == HeldPropKind.Grenade;
            if (needsPinPull && p < 0.22f)
            {
                float u = Mathf.SmoothStep(0f, 1f, p / 0.22f);
                target.RightUpperArmEuler = new Vector3(-50f, -14f, 18f);
                target.RightForearmEuler = new Vector3(-72f, -22f, 0f);
                target.LeftUpperArmEuler = Vector3.Lerp(new Vector3(-46f, 18f, -16f), new Vector3(-30f, -8f, -24f), u);
                target.LeftForearmEuler = Vector3.Lerp(new Vector3(-68f, 28f, 0f), new Vector3(-50f, 10f, 0f), u);
            }
            else if (p < 0.50f)
            {
                float start = needsPinPull ? 0.22f : 0f;
                float u = Mathf.SmoothStep(0f, 1f, (p - start) / (0.50f - start));
                target.TorsoEuler.y += Mathf.Lerp(0f, 40f, u);
                target.RightUpperArmEuler = Vector3.Lerp(new Vector3(-50f, -14f, 18f), new Vector3(-146f, -22f, 34f), u);
                target.RightForearmEuler = Vector3.Lerp(new Vector3(-72f, -22f, 0f), new Vector3(-64f, -12f, 0f), u);
                target.LeftUpperArmEuler = Vector3.Lerp(new Vector3(-30f, -8f, -24f), new Vector3(-70f, 10f, -18f), u);
                target.LeftForearmEuler = new Vector3(-18f, 8f, 0f);
            }
            else
            {
                float u = Mathf.SmoothStep(0f, 1f, (p - 0.50f) / 0.50f);
                target.TorsoEuler.y += Mathf.Lerp(40f, -28f, u);
                target.TorsoEuler.x += Mathf.Sin(u * Mathf.PI) * 14f;
                target.RightUpperArmEuler = Vector3.Lerp(new Vector3(-146f, -22f, 34f), new Vector3(16f, -14f, 16f), u);
                target.RightForearmEuler = Vector3.Lerp(new Vector3(-64f, -12f, 0f), new Vector3(-14f, 0f, 0f), u);
                target.LeftUpperArmEuler = Vector3.Lerp(new Vector3(-70f, 10f, -18f), new Vector3(12f, 0f, -18f), u);
                target.LeftForearmEuler = new Vector3(-28f, 0f, 0f);
                if (u > 0.35f)
                {
                    target.ActiveProp = HeldPropKind.None;
                    target.ActiveItemType = ItemType.None;
                }
            }
        }

        // 5d. 全套 UsableItem 使用动作（医疗包 / 肾上腺素 / 药片&糖果 / 可乐&绿汁畅饮 / 隐身帽&透视镜佩戴 / 冰雾壶放置 / 留声机摇柄通话）
        if (usingMed)
        {
            float pulse = Mathf.Sin(_medicalTime * 5.0f);
            if (_medicalKind == MedicalAnimKind.Adrenaline)
            {
                float jab = Mathf.SmoothStep(0f, 1f, Mathf.Sin(_medicalTime * 3.6f) * 0.5f + 0.5f);
                target.RightUpperArmEuler = new Vector3(Mathf.Lerp(-108f, -58f, jab), Mathf.Lerp(-14f, -26f, jab), 24f);
                target.RightForearmEuler = new Vector3(Mathf.Lerp(-38f, -92f, jab), -22f, 0f);
                target.LeftUpperArmEuler = new Vector3(-34f, 16f, -16f);
                target.LeftForearmEuler = new Vector3(-66f, 24f, 0f);
                target.TorsoEuler.x += 6f;
                target.ActiveProp = HeldPropKind.Syringe;
                if (target.ActiveItemType == ItemType.None) target.ActiveItemType = ItemType.Adrenaline;
            }
            else if (_medicalKind == MedicalAnimKind.Drink)
            {
                // 可乐 / 逆可乐 / 绿汁：前 0.5s 左手拧瓶盖 -> 右手高举瓶身仰头畅饮！
                float sip = Mathf.Clamp01((_medicalTime - 0.45f) / 0.45f);
                float gulp = Mathf.Sin(_medicalTime * 6.5f) * 4f * sip;
                target.HeadEuler.x -= Mathf.Lerp(0f, 24f, sip) + gulp * 0.4f;
                target.RightUpperArmEuler = Vector3.Lerp(new Vector3(-52f, -14f, 18f), new Vector3(-108f + gulp, -18f, 22f), sip);
                target.RightForearmEuler = Vector3.Lerp(new Vector3(-70f, -18f, 0f), new Vector3(-86f, -22f, 0f), sip);
                float twist = sip < 0.9f ? Mathf.Sin(_medicalTime * 14f) * 14f * (1f - sip) : 0f;
                target.LeftUpperArmEuler = Vector3.Lerp(new Vector3(-52f, 16f, -18f), new Vector3(-22f, 8f, -16f), sip);
                target.LeftForearmEuler = Vector3.Lerp(new Vector3(-72f + twist, 26f, 0f), new Vector3(-34f, 12f, 0f), sip);
                target.HandPropLocalEuler = new Vector3(Mathf.Lerp(16f, 118f, sip), 0f, 0f);
                target.ActiveProp = HeldPropKind.Drink;
                if (target.ActiveItemType == ItemType.None) target.ActiveItemType = ItemType.SCP207;
            }
            else if (_medicalKind == MedicalAnimKind.Pills)
            {
                // 止痛药 / SCP-500 / 糖果 / 棉花糖：抬手倒药仰头服下
                target.RightUpperArmEuler = new Vector3(-94f + pulse * 6f, -20f, 20f);
                target.RightForearmEuler = new Vector3(-88f, -20f, 0f);
                target.HeadEuler.x -= 16f;
                target.ActiveProp = HeldPropKind.Pills;
                if (target.ActiveItemType == ItemType.None) target.ActiveItemType = ItemType.SCP500;
            }
            else if (_medicalKind == MedicalAnimKind.Headgear)
            {
                // 隐身帽 SCP-268 / 透视镜 SCP-1344：双手优雅抬至头盔顶/面罩前佩戴！
                float don = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_medicalTime / 0.85f));
                target.HeadEuler.x += Mathf.Sin(don * Mathf.PI) * 10f;
                target.RightUpperArmEuler = Vector3.Lerp(new Vector3(-56f, -12f, 22f), new Vector3(-126f, -16f, 28f), don);
                target.RightForearmEuler = Vector3.Lerp(new Vector3(-68f, -20f, 0f), new Vector3(-92f, -26f, 0f), don);
                target.LeftUpperArmEuler = Vector3.Lerp(new Vector3(-56f, 12f, -22f), new Vector3(-126f, 16f, -28f), don);
                target.LeftForearmEuler = Vector3.Lerp(new Vector3(-68f, 20f, 0f), new Vector3(-92f, 26f, 0f), don);
                target.ActiveProp = HeldPropKind.Headgear;
                if (target.ActiveItemType == ItemType.None) target.ActiveItemType = ItemType.SCP268;
            }
            else if (_medicalKind == MedicalAnimKind.Canister)
            {
                // 冰雾壶 SCP-244a/b：前倾弯腰双手拧盖并将冰壶放置于前方
                float set = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_medicalTime / 0.95f));
                float twist = Mathf.Sin(_medicalTime * 12f) * 10f * (1f - set * 0.6f);
                target.TorsoEuler.x += Mathf.Lerp(4f, 22f, set);
                target.HeadEuler.x += Mathf.Lerp(6f, 20f, set);
                target.RightUpperArmEuler = Vector3.Lerp(new Vector3(-38f, -10f, 22f), new Vector3(-66f, -8f, 20f), set);
                target.RightForearmEuler = Vector3.Lerp(new Vector3(-76f, -22f, 0f), new Vector3(-34f, -18f, 0f), set);
                target.LeftUpperArmEuler = Vector3.Lerp(new Vector3(-42f, 12f, -22f), new Vector3(-66f, 8f, -20f), set);
                target.LeftForearmEuler = Vector3.Lerp(new Vector3(-76f + twist, 24f, 0f), new Vector3(-34f, 18f, 0f), set);
                target.ActiveProp = HeldPropKind.Canister;
                if (target.ActiveItemType == ItemType.None) target.ActiveItemType = ItemType.SCP244a;
            }
            else if (_medicalKind == MedicalAnimKind.Gramophone)
            {
                // 留声机 SCP-1576：右手稳托底座、左手持续画圈摇动发条曲柄 + 侧头倾听亡灵通话！
                float crank = _medicalTime * 8.5f;
                target.HeadEuler.z -= 12f;
                target.HeadEuler.x += 8f;
                target.RightUpperArmEuler = new Vector3(-40f, -10f, 20f);
                target.RightForearmEuler = new Vector3(-80f, -22f, 0f);
                target.LeftUpperArmEuler = new Vector3(-48f + Mathf.Sin(crank) * 12f, 14f + Mathf.Cos(crank) * 8f, -20f);
                target.LeftForearmEuler = new Vector3(-68f + Mathf.Cos(crank) * 18f, 26f, 0f);
                target.ActiveProp = HeldPropKind.Gramophone;
                if (target.ActiveItemType == ItemType.None) target.ActiveItemType = ItemType.SCP1576;
            }
            else
            {
                target.TorsoEuler.x += 10f;
                target.HeadEuler.x += 14f;
                var bag = new Vector3(.074f,-.021f,.291f);
                var touch = new Vector3(-.082f+.033f*pulse,.011f+.048f*pulse,.309f);
                TwoBoneArmIK.Solve(RightShoulderLocal,bag,RightElbowPoleLocal,
                    out target.RightUpperArmEuler,out target.RightForearmEuler);
                TwoBoneArmIK.Solve(LeftShoulderLocal,touch,LeftElbowPoleLocal,
                    out target.LeftUpperArmEuler,out target.LeftForearmEuler);
                target.HandPropLocalPos=new Vector3(0,-TwoBoneArmIK.ForearmLength,0);
                target.ActiveProp = HeldPropKind.Medkit;
                if (target.ActiveItemType == ItemType.None) target.ActiveItemType = ItemType.Medkit;
            }
        }

        // 5e. 拇指弹硬币（三段：弹飞 -> 抬头目送 -> 拍手接住！）
        if (_coinFlipTimer > 0f)
        {
            float p = 1f - (_coinFlipTimer / _coinFlipDuration);
            if (p < 0.25f)
            {
                float u = Mathf.SmoothStep(0f, 1f, p / 0.25f);
                target.RightUpperArmEuler = Vector3.Lerp(new Vector3(-42f, -10f, 14f), new Vector3(-86f, -8f, 18f), u);
                target.RightForearmEuler = Vector3.Lerp(new Vector3(-62f, -16f, 0f), new Vector3(-36f, -12f, 0f), u);
                target.HeadEuler.x -= 10f * u;
            }
            else if (p < 0.72f)
            {
                float u = Mathf.Sin(((p - 0.25f) / 0.47f) * Mathf.PI);
                target.RightUpperArmEuler = new Vector3(-74f - u * 10f, -8f, 18f);
                target.RightForearmEuler = new Vector3(-46f, -12f, 0f);
                target.HeadEuler.x -= 10f + u * 22f;
                target.HandPropLocalPos = new Vector3(0f, -0.310f + u * 0.42f, 0.06f);
                target.HandPropLocalEuler = new Vector3(p * 1440f, 0f, 0f);
            }
            else
            {
                float u = Mathf.SmoothStep(0f, 1f, (p - 0.72f) / 0.28f);
                float snap = Mathf.Sin(u * Mathf.PI);
                target.RightUpperArmEuler = new Vector3(-56f + snap * 14f, -10f, 16f);
                target.RightForearmEuler = new Vector3(-74f - snap * 18f, -18f, 0f);
                target.HeadEuler.x += snap * 12f;
            }
        }

        // 5f. 通用检视武器/卡片/道具（抬手倾斜凑近面罩端详）
        if (_inspectTimer > 0f && _meleeTimer <= 0f && _reloadTimer <= 0f && _throwTimer <= 0f && !usingMed)
        {
            float u = Mathf.Sin((1f - _inspectTimer / _inspectDuration) * Mathf.PI);
            target.RightUpperArmEuler = Vector3.Lerp(target.RightUpperArmEuler, new Vector3(-72f, -18f, 22f), u);
            target.RightForearmEuler = Vector3.Lerp(target.RightForearmEuler, new Vector3(-74f, -26f, 0f), u);
            target.HeadEuler.x += 6f * u;
            target.HeadEuler.z -= 8f * u;
            target.WeaponWorldYawOffset -= 26f * u;
        }

        // 5g. 刷卡 / 门 / 电梯 / 柜子 / 发电机 / 核弹 / 抓糖果 交互伸手
        if (_interactTimer > 0f && _throwTimer <= 0f && _meleeTimer <= 0f && !usingMed)
        {
            float u = Mathf.Sin((1f - _interactTimer / _interactDuration) * Mathf.PI);
            target.RightUpperArmEuler = Vector3.Lerp(target.RightUpperArmEuler, new Vector3(-78f, -6f, 14f), u);
            target.RightForearmEuler = Vector3.Lerp(target.RightForearmEuler, new Vector3(-18f, -8f, 0f), u);
        }

        // 5h. 拾取物品 / 丢弃物品 / 穿戴护甲拍胸整理
        if (_pickupTimer > 0f && _meleeTimer <= 0f && _throwTimer <= 0f && !usingMed)
        {
            float u = Mathf.Sin((1f - _pickupTimer / _pickupDuration) * Mathf.PI);
            target.TorsoEuler.x += 12f * u;
            target.RightUpperArmEuler = Vector3.Lerp(target.RightUpperArmEuler, new Vector3(-56f, -8f, 14f), u);
            target.RightForearmEuler = Vector3.Lerp(target.RightForearmEuler, new Vector3(-24f, -8f, 0f), u);
        }
        if (_dropTimer > 0f && _meleeTimer <= 0f && _throwTimer <= 0f && !usingMed)
        {
            float u = Mathf.Sin((1f - _dropTimer / _dropDuration) * Mathf.PI);
            target.RightUpperArmEuler = Vector3.Lerp(target.RightUpperArmEuler, new Vector3(-34f, -12f, 22f), u);
            target.RightForearmEuler = Vector3.Lerp(target.RightForearmEuler, new Vector3(-16f, -6f, 0f), u);
        }
        if (_armorPatTimer > 0f && _meleeTimer <= 0f && _throwTimer <= 0f && !usingMed)
        {
            float u = Mathf.Sin((1f - _armorPatTimer / _armorPatDuration) * Mathf.PI);
            target.RightUpperArmEuler = Vector3.Lerp(target.RightUpperArmEuler, new Vector3(-58f, -14f, 22f), u);
            target.RightForearmEuler = Vector3.Lerp(target.RightForearmEuler, new Vector3(-86f, -24f, 0f), u);
            target.LeftUpperArmEuler = Vector3.Lerp(target.LeftUpperArmEuler, new Vector3(-58f, 14f, -22f), u);
            target.LeftForearmEuler = Vector3.Lerp(target.LeftForearmEuler, new Vector3(-86f, 24f, 0f), u);
        }

        // 5i. 最高优先级：被缴械/捆绑双手高举投降！
        if (disarmed)
        {
            target.ActiveProp = HeldPropKind.None;
            target.ActiveItemType = ItemType.None;
            target.RightUpperArmEuler = new Vector3(-148f + breath * 2.2f, -14f, 28f);
            target.RightForearmEuler = new Vector3(-40f, -16f, 0f);
            target.LeftUpperArmEuler = new Vector3(-148f - breath * 2.2f, 14f, -28f);
            target.LeftForearmEuler = new Vector3(-40f, 16f, 0f);
        }

        // ========================= 6. 逐关节阻尼平滑（告别僵硬瞬切！） =========================
        return SmoothBlend(target, dt, steady);
    }

    private BonePoseFrame SmoothBlend(BonePoseFrame target, float dt, bool snapSteady = false)
    {
        if (!_hasBlendedPose || snapSteady)
        {
            _hasBlendedPose = true;
            _blended = target;
            return _blended;
        }

        bool explosive = _shootRecoil > 0.25f || _meleeTimer > 0f || _throwTimer > 0f;
        float coreK = 1f - Mathf.Exp(-dt * (explosive ? 16f : 11f));
        float limbK = 1f - Mathf.Exp(-dt * (explosive ? 22f : 13f));
        float followK = 1f - Mathf.Exp(-dt * (explosive ? 18f : 10.5f)); // 肘/膝略微滞后产生自然惯性随动

        _blended.PelvisOffset = Vector3.Lerp(_blended.PelvisOffset, target.PelvisOffset, coreK);
        _blended.PelvisEuler = LerpEuler(_blended.PelvisEuler, target.PelvisEuler, coreK);
        _blended.TorsoEuler = LerpEuler(_blended.TorsoEuler, target.TorsoEuler, coreK);
        _blended.HeadEuler = LerpEuler(_blended.HeadEuler, target.HeadEuler, limbK);

        _blended.LeftUpperArmEuler = LerpEuler(_blended.LeftUpperArmEuler, target.LeftUpperArmEuler, limbK);
        _blended.LeftForearmEuler = LerpEuler(_blended.LeftForearmEuler, target.LeftForearmEuler, followK);
        _blended.RightUpperArmEuler = LerpEuler(_blended.RightUpperArmEuler, target.RightUpperArmEuler, limbK);
        _blended.RightForearmEuler = LerpEuler(_blended.RightForearmEuler, target.RightForearmEuler, followK);

        _blended.LeftThighEuler = LerpEuler(_blended.LeftThighEuler, target.LeftThighEuler, limbK);
        _blended.LeftShinEuler = LerpEuler(_blended.LeftShinEuler, target.LeftShinEuler, followK);
        _blended.RightThighEuler = LerpEuler(_blended.RightThighEuler, target.RightThighEuler, limbK);
        _blended.RightShinEuler = LerpEuler(_blended.RightShinEuler, target.RightShinEuler, followK);

        _blended.HandPropLocalPos = Vector3.Lerp(_blended.HandPropLocalPos, target.HandPropLocalPos, limbK);
        _blended.HandPropLocalEuler = LerpEuler(_blended.HandPropLocalEuler, target.HandPropLocalEuler, limbK);

        _blended.ActiveProp = target.ActiveProp;
        _blended.ActiveItemType = target.ActiveItemType;
        _blended.WeaponWorldPitchOffset = Mathf.Lerp(_blended.WeaponWorldPitchOffset, target.WeaponWorldPitchOffset, limbK);
        _blended.WeaponWorldYawOffset = Mathf.Lerp(_blended.WeaponWorldYawOffset, target.WeaponWorldYawOffset, limbK);
        _blended.MuzzleFlash01 = target.MuzzleFlash01;
        _blended.MuzzleFlashIsEnergy = target.MuzzleFlashIsEnergy;
        return _blended;
    }

    private static readonly Vector3 RightShoulderLocal = new(0.215f, 0.177f, 0f);
    private static readonly Vector3 LeftShoulderLocal = new(-0.215f, 0.177f, 0f);
    private static readonly Vector3 RightElbowPoleLocal = new(0.85f, -0.55f, -0.35f);
    private static readonly Vector3 LeftElbowPoleLocal = new(-0.65f, -0.85f, 0.15f);

    /// <summary>
    /// 统一两骨解析 IK 持枪解算器：
    /// 1) 躯干自然侧身 torsoBladeYaw、头部反向回正看准星；
    /// 2) 由右手握把坐标 + 枪身朝向直接算出左手护木精确坐标，确保双手与枪身共处同一刚体坐标系；
    /// </summary>
    private static bool IsFirearm(HeldPropKind k) => k == HeldPropKind.Rifle || k == HeldPropKind.HeavyGun ||
        k == HeldPropKind.Shotgun || k == HeldPropKind.Pistol || k == HeldPropKind.Disruptor;

    private static void ApplyTwoHandWeaponIK(
        ref BonePoseFrame target,
        float torsoBladeYaw,
        float gunPitch,
        float gunYaw,
        Vector3 rightGripBody,
        Vector3 foregripGunOffset)
    {
        target.TorsoEuler.y += torsoBladeYaw;
        target.HeadEuler.y -= torsoBladeYaw * 0.90f;

        Vector3 pivot = new(0.14f, 0.34f, 0.14f);
        Quaternion pitchRot = Quaternion.Euler(gunPitch * 0.72f, 0f, 0f);
        // Scale the approach to the shorter GOC reach. Keep the sight above the breastplate.
        rightGripBody.z -= 0.052f;
        rightGripBody.x *= .87f;
        Vector3 pitchedRightGrip = pivot + pitchRot * (rightGripBody - pivot);
        pitchedRightGrip.y -= .235f;

        Quaternion gunRotBody = Quaternion.Euler(gunPitch, gunYaw, 0f);
        Vector3 leftGripBody = pitchedRightGrip + gunRotBody * foregripGunOffset;

        // 转换到当前 Pelvis + Torso 组合旋转的局部空间（严格补偿身体微晃与侧身）
        Quaternion torsoWorldRel = Quaternion.Euler(target.PelvisEuler + target.TorsoEuler);
        Quaternion invTorso = Quaternion.Inverse(torsoWorldRel);

        Vector3 rightGripTorso = invTorso * pitchedRightGrip;
        Vector3 leftGripTorso = invTorso * leftGripBody;

        TwoBoneArmIK.Solve(RightShoulderLocal, rightGripTorso, RightElbowPoleLocal,
            out target.RightUpperArmEuler, out target.RightForearmEuler);
        TwoBoneArmIK.Solve(LeftShoulderLocal, leftGripTorso, LeftElbowPoleLocal,
            out target.LeftUpperArmEuler, out target.LeftForearmEuler);

        target.HandPropLocalPos = new Vector3(0f, -TwoBoneArmIK.ForearmLength, 0f);
        target.HandPropLocalEuler = Vector3.zero;
        target.WeaponWorldPitchOffset = gunPitch;
        target.WeaponWorldYawOffset = gunYaw;
    }

    private static Vector3 LerpEuler(Vector3 a, Vector3 b, float t) =>
        Quaternion.Slerp(Quaternion.Euler(a),Quaternion.Euler(b),t).eulerAngles;

    private void ApplyDummySimulation(
        DummyActionPreset preset,
        float dt,
        ref float speed,
        ref float vy,
        ref bool grounded,
        ref float crouch,
        ref HeldPropKind prop,
        ref ItemType itemType,
        ref bool aiming,
        ref bool usingMed,
        ref bool radioTalking,
        ref bool disarmed,
        ref MicroHidLiveState microState,
        ref float microWindUp,
        out float syntheticJumpY)
    {
        syntheticJumpY = 0f;
        disarmed = false;
        _dummyAutoTriggerCooldown -= dt;
        HeldPropKind gunKind = ClassifyProp(DummyGunType, ItemCategory.Firearm);

        switch (preset)
        {
            case DummyActionPreset.Idle:
                speed = 0f;
                crouch = 0f;
                prop = gunKind;
                itemType = DummyGunType;
                break;

            case DummyActionPreset.Walk:
                speed = 3.5f;
                crouch = 0f;
                prop = gunKind;
                itemType = DummyGunType;
                break;

            case DummyActionPreset.Sprint:
                speed = 6.8f;
                crouch = 0f;
                prop = gunKind;
                itemType = DummyGunType;
                break;

            case DummyActionPreset.Crouch:
                speed = 0f;
                crouch = 1f;
                prop = gunKind;
                itemType = DummyGunType;
                aiming = true;
                break;

            case DummyActionPreset.Jump:
                prop = gunKind;
                itemType = DummyGunType;
                float cycle = (_time * 0.90f) % 1.45f;
                if (cycle < 0.72f)
                {
                    float u = cycle / 0.72f;
                    syntheticJumpY = Mathf.Sin(u * Mathf.PI) * 0.85f;
                    vy = Mathf.Cos(u * Mathf.PI) * 5.2f;
                    grounded = false;
                }
                else
                {
                    grounded = true;
                    vy = 0f;
                }
                break;

            case DummyActionPreset.Gun:
                speed = 0f;
                prop = gunKind;
                itemType = DummyGunType;
                aiming = false;
                break;

            case DummyActionPreset.HeavyGun:
                speed = 0f;
                prop = HeldPropKind.HeavyGun;
                itemType = DummyCustomItemType == ItemType.GunFRMG0 ? ItemType.GunFRMG0 : ItemType.GunLogicer;
                if (_dummyAutoTriggerCooldown <= 0f)
                {
                    TriggerShoot();
                    _dummyAutoTriggerCooldown = 0.22f;
                }
                break;

            case DummyActionPreset.Shotgun:
                speed = 0f;
                prop = HeldPropKind.Shotgun;
                itemType = ItemType.GunShotgun;
                aiming = true;
                if (_dummyAutoTriggerCooldown <= 0f)
                {
                    TriggerShoot();
                    _dummyAutoTriggerCooldown = 1.05f;
                }
                break;

            case DummyActionPreset.Pistol:
                speed = 0f;
                prop = HeldPropKind.Pistol;
                itemType = (DummyCustomItemType == ItemType.GunCOM15 || DummyCustomItemType == ItemType.GunCOM18 || DummyCustomItemType == ItemType.GunCom45)
                    ? DummyCustomItemType : ItemType.GunRevolver;
                aiming = (_time % 2.6f) < 1.3f;
                if (itemType == ItemType.GunRevolver && (_time % 2.6f) >= 1.3f && _revolverSpinTimer <= 0.02f && _dummyAutoTriggerCooldown <= 0f)
                {
                    TriggerRevolverSpin();
                    _dummyAutoTriggerCooldown = 1.4f;
                }
                else if (aiming && _dummyAutoTriggerCooldown <= 0f)
                {
                    TriggerShoot();
                    _dummyAutoTriggerCooldown = 0.55f;
                }
                break;

            case DummyActionPreset.Aim:
                speed = 0f;
                prop = gunKind;
                itemType = DummyGunType;
                aiming = true;
                break;

            case DummyActionPreset.Shoot:
                speed = 0f;
                prop = gunKind;
                itemType = DummyGunType;
                aiming = true;
                if (_dummyAutoTriggerCooldown <= 0f)
                {
                    TriggerShoot();
                    _dummyAutoTriggerCooldown = 0.24f;
                }
                break;

            case DummyActionPreset.Reload:
                speed = 0f;
                prop = gunKind;
                itemType = DummyGunType;
                if (_dummyAutoTriggerCooldown<=0f){TriggerReload(2.0f);_dummyAutoTriggerCooldown=3.1f;}
                break;

            case DummyActionPreset.Melee:
                speed = 0f;
                prop = DummyMeleeType == ItemType.SCP1509 ? HeldPropKind.Scp1509 : HeldPropKind.Melee;
                itemType = DummyMeleeType;
                if (_meleeTimer <= 0.02f && _dummyAutoTriggerCooldown <= 0f)
                {
                    bool heavy = (_time % 3.2f) > 2.1f;
                    TriggerMeleeSwing(heavy);
                    _dummyAutoTriggerCooldown = heavy ? 1.15f : 0.85f;
                }
                break;

            case DummyActionPreset.Scp1509:
                speed = 0f;
                prop = HeldPropKind.Scp1509;
                itemType = ItemType.SCP1509;
                if (_meleeTimer <= 0.02f && _dummyAutoTriggerCooldown <= 0f)
                {
                    TriggerMeleeSwing(heavy: false);
                    _dummyAutoTriggerCooldown = 0.82f;
                }
                break;

            case DummyActionPreset.MicroHID:
                speed = 0f;
                prop = HeldPropKind.MicroHID;
                itemType = ItemType.MicroHID;
                float mPhase = _time % 3.6f;
                if (mPhase < 0.7f)
                {
                    microState = MicroHidLiveState.Standby;
                    microWindUp = 0f;
                }
                else if (mPhase < 2.0f)
                {
                    microState = MicroHidLiveState.Charging;
                    microWindUp = (mPhase - 0.7f) / 1.3f;
                }
                else
                {
                    microState = MicroHidLiveState.Firing;
                    microWindUp = 1f;
                }
                break;

            case DummyActionPreset.Disruptor:
                speed = 0f;
                prop = HeldPropKind.Disruptor;
                itemType = ItemType.ParticleDisruptor;
                aiming = true;
                if (_dummyAutoTriggerCooldown <= 0f)
                {
                    TriggerShoot();
                    _dummyAutoTriggerCooldown = 0.78f;
                }
                break;

            case DummyActionPreset.Radio:
                speed = 0f;
                prop = HeldPropKind.Radio;
                itemType = ItemType.Radio;
                radioTalking = (_time % 2.8f) > 0.7f;
                break;

            case DummyActionPreset.Flash:
                speed = 0f;
                prop = HeldPropKind.Grenade;
                itemType = ItemType.GrenadeFlash;
                if (_throwTimer <= 0.02f && _dummyAutoTriggerCooldown <= 0f)
                {
                    TriggerThrow(true);
                    _dummyAutoTriggerCooldown = 1.55f;
                }
                break;

            case DummyActionPreset.Throw:
                speed = 0f;
                prop = HeldPropKind.Grenade;
                itemType = ItemType.GrenadeHE;
                if (_throwTimer <= 0.02f && _dummyAutoTriggerCooldown <= 0f)
                {
                    TriggerThrow(true);
                    _dummyAutoTriggerCooldown = 1.45f;
                }
                break;

            case DummyActionPreset.ThrowOrb:
                speed = 0f;
                prop = HeldPropKind.ThrowOrb;
                itemType = (DummyCustomItemType == ItemType.SCP2176 || DummyCustomItemType == ItemType.Snowball || DummyCustomItemType == ItemType.Coal)
                    ? DummyCustomItemType : ItemType.SCP018;
                if (_throwTimer <= 0.02f && _dummyAutoTriggerCooldown <= 0f)
                {
                    TriggerThrow(true);
                    _dummyAutoTriggerCooldown = 1.35f;
                }
                break;

            case DummyActionPreset.Med:
                speed = 0f;
                prop = HeldPropKind.Medkit;
                itemType = ItemType.Medkit;
                usingMed = true;
                _medicalKind = MedicalAnimKind.Medkit;
                break;

            case DummyActionPreset.Adrenaline:
                speed = 0f;
                prop = HeldPropKind.Syringe;
                itemType = ItemType.Adrenaline;
                usingMed = true;
                _medicalKind = MedicalAnimKind.Adrenaline;
                break;

            case DummyActionPreset.Pills:
                speed = 0f;
                prop = HeldPropKind.Pills;
                itemType = DummyCustomItemType == ItemType.Painkillers ? ItemType.Painkillers : ItemType.SCP500;
                usingMed = true;
                _medicalKind = MedicalAnimKind.Pills;
                break;

            case DummyActionPreset.Drink:
                speed = 0f;
                prop = HeldPropKind.Drink;
                itemType = (DummyCustomItemType == ItemType.AntiSCP207 || DummyCustomItemType == ItemType.SCP1853)
                    ? DummyCustomItemType : ItemType.SCP207;
                usingMed = true;
                _medicalKind = MedicalAnimKind.Drink;
                break;

            case DummyActionPreset.Headgear:
                speed = 0f;
                prop = HeldPropKind.Headgear;
                itemType = DummyCustomItemType == ItemType.SCP1344 ? ItemType.SCP1344 : ItemType.SCP268;
                usingMed = true;
                _medicalKind = MedicalAnimKind.Headgear;
                break;

            case DummyActionPreset.Canister:
                speed = 0f;
                prop = HeldPropKind.Canister;
                itemType = DummyCustomItemType == ItemType.SCP244b ? ItemType.SCP244b : ItemType.SCP244a;
                usingMed = true;
                _medicalKind = MedicalAnimKind.Canister;
                break;

            case DummyActionPreset.Gramophone:
                speed = 0f;
                prop = HeldPropKind.Gramophone;
                itemType = ItemType.SCP1576;
                usingMed = true;
                _medicalKind = MedicalAnimKind.Gramophone;
                break;

            case DummyActionPreset.Lantern:
                speed = 2.6f;
                prop = HeldPropKind.Lantern;
                itemType = ItemType.Lantern;
                break;

            case DummyActionPreset.Coin:
                speed = 0f;
                prop = HeldPropKind.Coin;
                itemType = ItemType.Coin;
                if (_coinFlipTimer <= 0.02f && _dummyAutoTriggerCooldown <= 0f)
                {
                    TriggerCoinFlip();
                    _dummyAutoTriggerCooldown = 1.65f;
                }
                break;

            case DummyActionPreset.Item:
                speed = 0f;
                prop = HeldPropKind.Keycard;
                itemType = DummyCustomItemType != ItemType.None ? DummyCustomItemType : ItemType.KeycardO5;
                if (_inspectTimer <= 0.02f && _dummyAutoTriggerCooldown <= 0f)
                {
                    TriggerInspect();
                    _dummyAutoTriggerCooldown = 1.8f;
                }
                break;

            case DummyActionPreset.Interact:
                speed = 0f;
                prop = HeldPropKind.Keycard;
                itemType = ItemType.KeycardO5;
                if (_interactTimer <= 0.02f && _dummyAutoTriggerCooldown <= 0f)
                {
                    TriggerInteract();
                    _dummyAutoTriggerCooldown = 1.1f;
                }
                break;

            case DummyActionPreset.Surrender:
                speed = 0f;
                disarmed = true;
                prop = HeldPropKind.None;
                itemType = ItemType.None;
                break;
        }
    }

    public static HeldPropKind ClassifyProp(ItemType type, ItemCategory category)
    {
        if (type == ItemType.None)
            return HeldPropKind.None;

        return type switch
        {
            // 特殊重型武器 & 近战
            ItemType.MicroHID => HeldPropKind.MicroHID,
            ItemType.ParticleDisruptor => HeldPropKind.Disruptor,
            ItemType.SCP1509 => HeldPropKind.Scp1509,
            ItemType.Jailbird => HeldPropKind.Melee,

            // 重机枪 & 泵动霰弹枪 & 手枪/左轮 & 步枪/冲锋枪
            ItemType.GunLogicer or ItemType.GunFRMG0 => HeldPropKind.HeavyGun,
            ItemType.GunShotgun => HeldPropKind.Shotgun,
            ItemType.GunCOM15 or ItemType.GunCOM18 or ItemType.GunCom45 or ItemType.GunRevolver => HeldPropKind.Pistol,
            ItemType.GunE11SR or ItemType.GunAK or ItemType.GunA7 or ItemType.GunCrossvec or ItemType.GunFSP9 or ItemType.GunSCP127 => HeldPropKind.Rifle,

            // 投掷物（拔销雷 vs 直接单手抛掷球/灯泡/雪球/煤）
            ItemType.GrenadeHE or ItemType.GrenadeFlash => HeldPropKind.Grenade,
            ItemType.SCP018 or ItemType.SCP2176 or ItemType.Snowball or ItemType.Coal or ItemType.SpecialCoal => HeldPropKind.ThrowOrb,

            // 医疗 & 饮品 & 糖果
            ItemType.Medkit => HeldPropKind.Medkit,
            ItemType.Adrenaline => HeldPropKind.Syringe,
            ItemType.Painkillers or ItemType.SCP500 or ItemType.SCP330 or ItemType.MarshmallowItem => HeldPropKind.Pills,
            ItemType.SCP207 or ItemType.AntiSCP207 or ItemType.SCP1853 => HeldPropKind.Drink,

            // SCP 穿戴/重罐/留声机
            ItemType.SCP268 or ItemType.SCP1344 => HeldPropKind.Headgear,
            ItemType.SCP244a or ItemType.SCP244b => HeldPropKind.Canister,
            ItemType.SCP1576 => HeldPropKind.Gramophone,

            // 通讯 / 照明 / 硬币
            ItemType.Radio => HeldPropKind.Radio,
            ItemType.Flashlight => HeldPropKind.Flashlight,
            ItemType.Lantern => HeldPropKind.Lantern,
            ItemType.Coin => HeldPropKind.Coin,

            // 兜底按 Category 分流（覆盖全部 16 种门禁卡、凭证、磁带等）
            _ => category switch
            {
                ItemCategory.Radio => HeldPropKind.Radio,
                ItemCategory.Firearm or ItemCategory.SpecialWeapon => HeldPropKind.Rifle,
                ItemCategory.Grenade => HeldPropKind.Grenade,
                ItemCategory.Medical => HeldPropKind.Pills,
                _ => HeldPropKind.Keycard,
            },
        };
    }
}
