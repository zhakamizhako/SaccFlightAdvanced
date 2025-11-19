using System;
using SaccFlightAndVehicles;
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;
using UnityEngine.UI;
using VRC.Udon.Common.Interfaces;
using Random = UnityEngine.Random;

/*
 * TODO
 * - Make public caller for extensions to call CoVehicleController to check engine states
 * - ZHK_G_EngineUpdate
 * 
 * 
 */

[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
public class ZHK_Engine_Controller : UdonSharpBehaviour
{
    private float syncTimer = 0f;
    private float syncTime = 0.8f;
    public Text[] FuelText;
    public Text[] RPMText;
    public Text[] FuelConsumptionText;
    public Text[] TemperatureText;
    public float FuelLowerLimit = 0f;
    public float FuelUpperLimit = 23280;
    public float fuelConsumptionMultiplier = 60;

    private float consumptionRate = 0f;
    private float fuelNormalize = 0f;
    private float maxFuel = 0f;
    private float tempFuelConsumption = 0f;
    private float fuelconsumptionOutput = 0f;
    private float rpmoutput = 0f;
    private float rpmoutputa = 0f;
    private float tempOutput = 0f;


    public int EngineNumber = 0;
    private float _prevOutput = 0f;
    public float EngineOutputLerp = 0f;
    [UdonSynced()] public float targetEngineOutput = 0f;
    public float EngineOutput = 0f;

    public Transform ThrustArea;
    public UdonBehaviour SAV;

    public SaccAirVehicle SAVObject;

    private ConstantForce VehicleConstantForce;
    private Transform CenterOfMass;
    public Rigidbody VehicleRigidBody;
    public Transform VehicleTransform;
    public float InputThrottle = 0f;

    #region AudioStuff

    public AudioSource Engine;
    public AudioSource EngineFront;
    public AudioSource EngineBack;
    public AudioSource EngineHighRPM;
    public AudioSource EngineHighRPMBack;
    public AudioSource EngineHighRPMFront;
    public AudioSource Thrust;
    public AudioSource AfterburnerLoop;

    public AudioSource Engine_Inside;
    public AudioSource EngineHighRPM_Inside;
    public AudioSource AfterburnerLoop_Inside;

    public AudioSource EngineStartup;
    public AudioSource EngineShutdown;

    public AudioSource EngineStartup_Inside;
    public AudioSource EngineShutdown_Inside;
    #endregion

    public bool useSFXSTUDIO;
    public bool HighRPMSinglePitch = true;

    private float G_PlaneInsidePitch;
    public float PlaneInsidePitchLerpValueOn = 2.25f;
    public float PlaneInsideVolLerpValueOn = .72f;
    public float DeltaTime = 0f;
    public float G_PlaneInsideVolume;
    public float PlaneIdleVolume = 0f;
    public float PlaneIdleTargetVolume = 1f;
    public float PlaneIdleVolLerpValueOn = .72f;

    public float n_angle = 0f;
    public float backGroup = 0f;
    public float frontGroup = 0f;
    public float afterburnerPoint = 0.75f;

    public float frontBoost = 0f;
    public float backBoost = 0f;
    private Vector3 LocalPlayerPos;
    private VRCPlayerApi localPlayer;
    [System.NonSerializedAttribute] public float PlaneIdlePitch;
    [System.NonSerializedAttribute] public float PlaneThrustVolume;
    public float PlaneIdlePitchLerpValueOn = .54f;
    public float PlaneThrustVolLerpValueOff = 1.08f;
    public float PlaneIdlePitchLerpValueOff = .09f;
    public float PlaneIdleVolLerpValueOff = .09f;
    private float PlaneThrustTargetVolume;
    public float InVehicleThrustVolumeFactor = .09f;
    public float PlaneThrustVolLerpValueOn = 1.08f;
    private float PlaneThrustPitch;
    private float StartPlaneThrustPitch;
    public float targetPitch_inside = 0f;
    public float targetPitch_outside = 0f;


    // public ZHK_Engine_Manager EngineManager;
    public bool Piloting;
    public bool Passenger;


    [UdonSynced(), FieldChangeCallback(nameof(EngineStarted))]
    private bool _EngineStarted = false;

    public bool AfterburnerOn = false;

    public bool EngineStarted
    {
        get => _EngineStarted;
        set
        {
            Debug.Log("enginestarted debug " + value);
            if (!value)
            {
                playedStart = false;
                playedStop = true;
            }

            if (value)
            {
                PlaneIdleTargetVolume = 1;
                playedStart = true;
                playedStop = false;
            }

            _EngineStarted = value;
            _playedStart = value;
            if (!value)
            {
                engineStartupTimer = 0f;
            }

            if (Engine)
            {
                Engine.Play();
            }

            if (Engine_Inside)
            {
                Engine_Inside.Play();
            }

            if (EngineParam_EngineStarting.Length > 0)
            {
                UpdateAnimation(EngineParam_EngineStarting, value);
            }
            RequestSerialization();
        }
    }

    public bool useGlobalThrottle;

    [FieldChangeCallback(nameof(playedStart))]
    private bool _playedStart;

    private bool playedStart
    {
        get => _playedStart;
        set
        {
            _playedStart = value;

            if (value)
            {
                if (!PlayerInside && EngineStartup) EngineStartup.Play();
                if (PlayerInside && EngineStartup_Inside) EngineStartup_Inside.Play();
                if (PlayerInside && Engine_Inside) Engine_Inside.Play();
            }
        }
    }

    [FieldChangeCallback(nameof(playedStop))]
    private bool _playedStop;

    private bool playedStop
    {
        get => _playedStop;
        set
        {
            _playedStop = value;
            if (value && _playedStop)
            {
                if (!PlayerInside && EngineShutdown) EngineShutdown.Play();
                if (PlayerInside && EngineShutdown_Inside) EngineShutdown_Inside.Play();
            }
        }
    }
    
    [UdonSynced] [FieldChangeCallback(nameof(EngineOn))]
    private bool _EngineOn = false;

    public bool EngineOn
    {
        set
        {
            Debug.Log("Callback _EngineOn");
            _EngineOn = value;
            RequestSerialization();
            if (animatorController != null && animatorController.Length > 0)
            {
                if (EngineParam_EngineOn != "")
                {
                    foreach (var x in animatorController)
                    {
                        x.SetBool(EngineParam_EngineOn, value);
                    }
                }
            }

            if (value)
            {
                playedStop = false;
                playedStart = true;
                
                if (PlayerInside)
                {
                    Debug.Log("Setting Play audio's inside...");
                    if (Engine_Inside) Engine_Inside.Play();
                    if (EngineHighRPM_Inside) EngineHighRPM_Inside.Play();
                    if (Thrust) Thrust.Play();
                }
                else
                {
                    Debug.Log("Setting Play audio's Outside...");
                    if (Engine) Engine.Play();
                    if (EngineBack) EngineBack.Play();
                    if (EngineFront) EngineFront.Play();
                    if (EngineHighRPM) EngineHighRPM.Play();
                    if (EngineHighRPMBack) EngineHighRPMBack.Play();
                    if (EngineHighRPMFront) EngineHighRPMFront.Play();
                    if (Thrust) Thrust.Play();
                }
            }
            else
            {
                playedStop = true;
                playedStart = false;
                if (PlayerInside)
                {
                    if(EngineShutdown_Inside)EngineShutdown_Inside.Play();
                }
                else
                {
                    if(EngineShutdown)EngineShutdown.Play();
                }
            }

            EntityControl.SendEventToExtensions("ZHK_O_QueryEngineStatus");
        }
        get => _EngineOn;
    }

    public void ZHK_G_SetEngineOn()
    {
        EngineOn = true;
        if(Networking.IsOwner(gameObject))RequestSerialization();
    }

    public void ZHK_G_SetEngineOff()
    {
        if (EngineOn) EngineOn = false;
        if (EngineStarted) EngineStarted = false;
        EntityControl.SendEventToExtensions("ZHK_O_QueryEngineStatus");
    }

    public void ZHK_G_StartEngine()
    {
        EngineStarted = true;
        if(Networking.IsOwner(gameObject))RequestSerialization();
    }

    public void ZHK_G_StopEngine()
    {
        EngineStarted = false;
        EngineOn = false;
        if(Networking.IsOwner(gameObject))RequestSerialization();
    }

    public void ZHK_KillEngine_Callback()
    {
        if (Networking.IsOwner(gameObject))
        {
            Health = 0;
            RequestSerialization();   
        }
    }

    public void ZHK_KillEngine_1()
    {
        if(EngineNumber==0)  ZHK_KillEngine_Callback();
    }

    public void ZHK_KillEngine_2()
    {
        if(EngineNumber==1)  ZHK_KillEngine_Callback();
    }
    public void ZHK_KillEngine_3()
    {
        if(EngineNumber==2)  ZHK_KillEngine_Callback();
    }
    public void ZHK_KillEngine_4()
    {
        if(EngineNumber==3)  ZHK_KillEngine_Callback();
    }

    private float aoa = 0f;
    private float gs = 0f;
    private float prevThrottle = 0f;
    public float ThrottleInput = 0f;
    public float AccelerationResponse;
    public float EngineSpoolDownSpeedMulti;
    public float MinFuelConsumption = .25f;
    public float FuelConsumption = 1;
    public float FuelConsumptionAB;
    public float ThrottleStrength;
    [System.NonSerializedAttribute] public float ThrottleStrengthAB;
    private float EngineOutputLastFrame;
    public float AfterburnerThrustMulti;
    public float FuelConsumptionABMulti = 3f;
    public float ThrottleAfterburnerPoint;
    private float ThrottleNormalizer;
    public float ABNormalizer;
    public bool HasAfterburner;
    public bool DoorsClosed;

    private float _prefFuel = 0f;
    [UdonSynced(UdonSyncMode.None)] public float Fuel;
    public float MaxFuel = 0f;

    [FieldChangeCallback(nameof(PlayerInside))]
    public bool _PlayerInside;

    public bool PlayerInside
    {
        get => _PlayerInside;
        set
        {
            _PlayerInside = value;
            if (value)
            {
                if (Engine_Inside) Engine_Inside.Play();
                if (EngineHighRPM_Inside) EngineHighRPM_Inside.Play();
                if (Engine) Engine.Stop();
                if (EngineBack) EngineBack.Stop();
                if (EngineFront) EngineFront.Stop();
                if (EngineHighRPM) EngineHighRPM.Stop();
                if (EngineHighRPMBack) EngineHighRPMBack.Stop();
                if (EngineHighRPMFront) EngineHighRPMFront.Stop();
            }
            else
            {
                if (Engine_Inside) Engine_Inside.Stop();
                if (EngineHighRPM_Inside) EngineHighRPM_Inside.Stop();
                if (Engine) Engine.Play();
                if (EngineBack) EngineBack.Play();
                if (EngineFront) EngineFront.Play();
                if (EngineHighRPM) EngineHighRPM.Play();
                if (EngineHighRPMBack) EngineHighRPMBack.Play();
                if (EngineHighRPMFront) EngineHighRPMFront.Play();
            }
        }
    }

    private float _prevHealth = 0f;
    [UdonSynced(UdonSyncMode.None)] public float Health = 100;
    [HideInInspector] public float startHealth = 0f;
    public Transform ScaleTransform;

    [FieldChangeCallback(nameof(ScaleOffset))]
    private float _ScaleOffset = 1;

    public float ScaleOffset
    {
        set
        {
            // if (!EngineManager)
            {
                _ScaleOffset = value;
                ScaleTransform.localScale = ScaleTransform.localScale * value;
            }
        }
        get => _ScaleOffset;
    }

    public Animator[] animatorController;
    public String EngineParam_Output;
    public String EngineParam_EngineOn;
    public String EngineParam_Throttle;
    public String EngineParam_EngineStarting;
    public float PlaneInsideInitialVolume;
    public float PlaneInsideTargetVolume;
    public float randomTendencyMin = 0f;
    public float randomTendencyMax = .2f;

    public bool ApplyTorque = true;


    private bool InEditor = true;
    public float engineStartupTime = 5f;
    public float engineStartupTimer = 0f;

    public bool initialized = false;

    public SAV_SoundController SAVSoundController;
    private SaccEntity EntityControl;

    [Header("Compression Stall stuff")] public AudioSource CompressorStallAudioSource;
    public AudioClip ComrpessorStallOneShot;
    public bool DoCompressionStalls;
    public bool ShutdownEngineOnNoAirflow = false;
    public bool DoCompressionStallOnlyOnInverted;
    public float CompressionStallAOAThreshold = 20f;
    public float WaitTillCompressionRestart = 1f;
    public float compressionRestartTimer = 0f;
    public float airflowDown = 0.008f;
    public float AirflowHealth = 0f;
    public float MinAirflowHealthCompressionStart = .5f;
    public float AirflowMinShutdown = .1f;
    public bool autoRestartEngine = false;
    public float CompressionStallDivider = .6f;
    public float NegativeGsMax = -5f;
    public float AirflowDeductCompression = .2f;
    public bool DoCompressionStallOnDamage = false;
    public float healthBeforeCompressionStarts = 50f;
    public String compressionStallString;
    public float TimeDivider = 7f;

    public String AnimationEngineHealth = "";

    public ParticleSystem CompressionStallParticle;

    public float CullSound = 5000;

    public float afterburnerRPM = .75f;

    public void SFEXT_L_EntityStart()
    {
        startHealth = Health;
        gameObject.SetActive(true);
        localPlayer = Networking.LocalPlayer;
        if (localPlayer != null)
        {
            InEditor = false;
        }

        SAVObject = SAV.GetComponent<SaccAirVehicle>();

        MaxFuel = Fuel;
        FuelConsumptionAB = (FuelConsumption * FuelConsumptionABMulti) - FuelConsumption;
        ThrottleStrengthAB = (ThrottleStrength * AfterburnerThrustMulti) - ThrottleStrength;
        VehicleRigidBody = (Rigidbody) SAV.GetProgramVariable("VehicleRigidbody");
        VehicleConstantForce = (ConstantForce) SAV.GetProgramVariable("VehicleConstantForce");
        CenterOfMass = (Transform) SAV.GetProgramVariable("CenterOfMass");
        bool AutoAdjustValuesToMass = (bool) SAV.GetProgramVariable("AutoAdjustValuesToMass");
        EntityControl = (SaccEntity) SAV.GetProgramVariable("EntityControl");

        if (!SAVSoundController)
        {
            SAVSoundController =
                (SAV_SoundController) EntityControl.GetExtention(GetUdonTypeName<SAV_SoundController>());
        }

        if (AutoAdjustValuesToMass)
        {
            float RBMass = VehicleRigidBody.mass;
            ThrottleStrength *= RBMass;
        }

        if (ThrustArea == null)
        {
            ThrustArea = transform;
        }

        if (Engine_Inside)
        {
            PlaneInsideInitialVolume = PlaneInsideTargetVolume = Engine_Inside.volume;
        }

        if (Thrust)
        {
            PlaneThrustTargetVolume = Thrust.volume;
            PlaneThrustPitch = StartPlaneThrustPitch = Thrust.pitch;
        }

        if (Engine)
        {
            PlaneIdleTargetVolume = Engine.volume;
        }

        initialized = true;

        if (RPMText.Length > 0)
        {
            foreach (var x in RPMText)
            {
                x.text = "0";
            }
        }

        // offset = ThrustArea.position + ((CenterOfMass.position - ThrustArea.position) * ScaleOffset);
    }

    public void SFEXT_O_ReSupply()
    {
        Health = startHealth;
    }

    public void instartStart()
    {
        if (Networking.IsOwner(gameObject))
        {
            EngineOn = true;
            RequestSerialization();
        }
    }

    // public void Update()
    // {
    //     
    // }

    // public void SFEXT_O_DoorsClosed()
    // {
    //     DoorsClosed = true;
    //     PlayerInside = true;
    // }
    //
    // public void SFEXT_O_DoorsOpened()
    // {
    //     DoorsClosed = false;
    //     PlayerInside = false;
    // }

    public void SFEXT_O_CanopyBreak()
    {
        if (Passenger || Piloting)
        {
            DoorsClosed = false;
            PlayerInside = false;
        }
    }

    public void SFEXT_O_CanopyClosed()
    {
        if (Passenger || Piloting)
        {
            DoorsClosed = true;
            PlayerInside = true;
        }
    }

    public void ZHAK_EngineDamageEvent()
    {
        if (Networking.IsOwner(gameObject))
        {
            Health = Health - 10;
            RequestSerialization();
        }
    }

    public void ZHAK_EngineDestroyedEvent()
    {
        foreach (Animator x in animatorController)
        {
            x.SetFloat(AnimationEngineHealth, 0);
        }
    }

    public void ZHAK_AnimationSync()
    {
        foreach (Animator x in animatorController)
        {
            x.SetFloat(AnimationEngineHealth, Health / startHealth);
        }
    }

    public void SFEXT_O_RespawnButton()
    {
        EngineOn = false;
        EngineStarted = false;
        InstantStop();
        RequestSerialization();
    }

    public void SFEXT_O_CanopyOpen()
    {
        if (Passenger || Piloting)
        {
            DoorsClosed = false;
            PlayerInside = false;
        }
    }

    public void SFEXT_O_Explode()
    {
        EngineOn = false;
        DoorsClosed = false;
        EngineStarted = false;
        PlayerInside = false;
        ZHK_G_SetEngineOff();
        InstantStop();
        if(Networking.IsOwner(gameObject))RequestSerialization();
    }

    public void InstantStop()
    {
        PlaneIdleTargetVolume = 0;
        PlaneIdlePitch = 0;
        if (Engine)
        {
            Engine.pitch = 0;
            Engine.volume = 0;
            Engine.Stop();
        }

        if (EngineFront)
        {
            EngineFront.pitch = 0;
            EngineFront.volume = 0;
            EngineFront.Stop();
        }

        if (EngineBack)
        {
            EngineBack.pitch = 0;
            EngineBack.volume = 0;
            EngineBack.Stop();
        }

        if (EngineHighRPM)
        {
            EngineHighRPM.pitch = 0;
            EngineHighRPM.volume = 0;
            EngineHighRPM.Stop();
        }

        if (EngineHighRPMBack)
        {
            EngineHighRPMBack.pitch = 0;
            EngineHighRPMBack.volume = 0;
            EngineHighRPMBack.Stop();
        }

        if (EngineHighRPMFront)
        {
            EngineHighRPMFront.pitch = 0;
            EngineHighRPMFront.volume = 0;
            EngineHighRPMFront.Stop();
        }

        if (Thrust)
        {
            Thrust.pitch = 0;
            Thrust.volume = 0;
            Thrust.Stop();
        }

        if (AfterburnerLoop)
        {
            AfterburnerLoop.pitch = 0;
            AfterburnerLoop.volume = 0;
            AfterburnerLoop.Stop();
        }

        if (Engine_Inside)
        {
            Engine_Inside.pitch = 0;
            Engine_Inside.volume = 0;
            Engine_Inside.Stop();
        }

        if (EngineHighRPM_Inside)
        {
            EngineHighRPM_Inside.pitch = 0;
            EngineHighRPM_Inside.volume = 0;
            EngineHighRPM_Inside.Stop();
        }

        if (AfterburnerLoop_Inside)
        {
            AfterburnerLoop_Inside.pitch = 0;
            AfterburnerLoop_Inside.volume = 0;
            AfterburnerLoop_Inside.Stop();
        }

        if (EngineStartup)
        {
            EngineStartup.pitch = 0;
            EngineStartup.volume = 0;
            EngineStartup.Stop();
        }

        if (EngineShutdown)
        {
            EngineShutdown.pitch = 0;
            EngineShutdown.volume = 0;
            EngineShutdown.Stop();
        }

        if (EngineStartup_Inside)
        {
            EngineStartup_Inside.pitch = 0;
            EngineStartup_Inside.volume = 0;
            EngineStartup_Inside.Stop();
        }

        if (EngineShutdown_Inside)
        {
            EngineShutdown_Inside.pitch = 0;
            EngineShutdown_Inside.volume = 0;
            EngineShutdown_Inside.Stop();
        }
    }

    public void SFEXT_O_MoveToSpawn()
    {
        EngineOn = false;
        ZHK_G_SetEngineOff();
        InstantStop();
        if(Networking.IsOwner(gameObject))RequestSerialization();
    }

    public void SFEXT_G_ReAppear()
    {
        EngineOn = false;
        ZHK_G_SetEngineOff();
        InstantStop();
        if(Networking.IsOwner(gameObject))RequestSerialization();
    }

    public void SFEXT_O_PilotEnter()
    {
        Piloting = true;
        if (SAVObject.EngineOnOnEnter)
        {
            EngineStarted = true;
            EngineOn = true;
            var x = (SaccEntity) SAV.GetProgramVariable("EntityControl");
            x.SendEventToExtensions("SFEXT_G_EngineOn");
            x.SendEventToExtensions("ZHK_O_QueryEngineStatus");
        }
    }

    public void SFEXT_O_PilotExit()
    {
        Piloting = false;
        PlayerInside = false;
    }

    public void SFEXT_P_PassengerEnter()
    {
        Passenger = true;
    }

    public void SFEXT_P_PassengerExit()
    {
        Passenger = false;
        PlayerInside = false;
    }

    public void CompressionStall()
    {
        compressionRestartTimer = 0;

        if (Piloting)
        {
            EngineOutput = Mathf.Clamp(EngineOutput / CompressionStallDivider, 0, 1);
        }

        // if (CompressionStallParticle)
        // {
        //     CompressionStallParticle.Emit(1);
        // }


        AirflowHealth = AirflowHealth - AirflowDeductCompression;
        if (AirflowHealth < AirflowMinShutdown && ShutdownEngineOnNoAirflow)
        {
            EngineOn = false;
            if (!autoRestartEngine)
            {
                EngineStarted = false;
            }
        }

        SendCustomNetworkEvent(NetworkEventTarget.All, nameof(CompressionStallEffects));
    }

    public void CompressionStallEffects()
    {
        foreach (Animator x in animatorController)
        {
            x.SetTrigger(compressionStallString);
        }

        if (CompressorStallAudioSource && ComrpessorStallOneShot)
        {
            CompressorStallAudioSource.PlayOneShot(ComrpessorStallOneShot);
        }

        if (CompressionStallParticle)
        {
            CompressionStallParticle.Emit(1);
        }
    }

    public void EngineLogic()
    {
        aoa = SAVObject.AngleOfAttack;
        gs = SAVObject.VertGs;
        AirflowHealth = Mathf.Lerp(AirflowHealth, 1, Time.deltaTime / TimeDivider);
        if (EngineOn && Piloting)
        {
            if (DoCompressionStalls)
            {
                bool compressionDamage = false;
                if (compressionRestartTimer <= WaitTillCompressionRestart)
                {
                    compressionRestartTimer = compressionRestartTimer + Time.deltaTime;
                }

                if (compressionRestartTimer >= WaitTillCompressionRestart)
                {
                    if (DoCompressionStallOnlyOnInverted || Health < 1)
                    {
                        float dotProduct = Vector3.Dot(SAVObject.VehicleRigidbody.transform.up, Vector3.up);
                        if (dotProduct < 0 && gs < NegativeGsMax || Health < 1)
                        {
                            compressionDamage = true;
                        }
                    }
                    else
                    {
                        if (aoa > CompressionStallAOAThreshold)
                        {
                            compressionDamage = true;
                        }
                    }
                }

                if (compressionDamage)
                {
                    AirflowHealth = AirflowHealth - (Random.Range(0, airflowDown));
                    if (AirflowHealth < MinAirflowHealthCompressionStart)
                    {
                        CompressionStall();
                    }
                }
            }
        }

        if (useGlobalThrottle)
        {
            ThrottleInput = (float) SAV.GetProgramVariable("ThrottleInput");
            if (!Mathf.Approximately(prevThrottle, ThrottleInput))
            {
                prevThrottle = ThrottleInput;
                RequestSerialization();
            }
            
        }

        if (EngineStarted && !EngineOn)
        {
            if (engineStartupTimer < engineStartupTime)
            {
                engineStartupTimer = engineStartupTimer + Time.deltaTime;
            }
            else
            {
                engineStartupTimer = 0f;
                EngineOn = true;
                var x = (SaccEntity) SAV.GetProgramVariable("EntityControl");
                SAV.SetProgramVariable("_EngineOn", true);
                x.SendEventToExtensions("EngineStartupFinish");
                x.SendEventToExtensions("SFEXT_G_EngineOn");
                x.SendEventToExtensions("ZHK_O_QueryEngineStatus");
            }
        }

        if (EngineOn)
        {
            float rr = Random.Range(randomTendencyMin, randomTendencyMax);
            if (EngineOutput < ThrottleInput)
            {
                EngineOutput = Mathf.Lerp(EngineOutput, ThrottleInput, (AccelerationResponse * (DeltaTime * rr)));
            }
            else
            {
                EngineOutput = Mathf.Lerp(EngineOutput, ThrottleInput,
                    AccelerationResponse * EngineSpoolDownSpeedMulti * DeltaTime);
            }


            if (!HasAfterburner)
            {
                ThrottleAfterburnerPoint = 1;
            }

            ThrottleNormalizer = 1 / ThrottleAfterburnerPoint;
            ABNormalizer = 1 / (1 - ThrottleAfterburnerPoint);
            ThrottleStrengthAB = (ThrottleStrength * AfterburnerThrustMulti) - ThrottleStrength;

            Vector2 Outputs = UnpackThrottles(EngineOutput);
            float Thrust = (Mathf.Min(Outputs.x) //Throttle
                            * ThrottleStrength
                            + Mathf.Max(Outputs.y, 0) //Afterburner throttle
                            * ThrottleStrengthAB);
            EngineOutputLastFrame = EngineOutput;

            Vector3 thrustZ = ThrustArea.TransformDirection(Vector3.forward) * Thrust;
            // Debug.Log("Applying force to rigidbody: {"+thrustZ+"}", VehicleRigidBody);
            VehicleRigidBody.AddForceAtPosition(thrustZ, ThrustArea.position);
            if (ApplyTorque)
            {
                Vector3 Enginetorque = ThrustArea.up * EngineOutput;
                Vector3 torque = ThrustArea.TransformDirection(Enginetorque);
                VehicleRigidBody.AddTorque(torque);
            }

            fuelEvents();
        }
        else
        {
            EngineOutput = Mathf.Lerp(EngineOutput, 0, AccelerationResponse * EngineSpoolDownSpeedMulti * DeltaTime);
        }
    }

    public void FixedUpdate()
    {
        if (Networking.IsOwner(gameObject)) EngineLogic();
    }

    public void Update()
    {
        if (!initialized) return;
        if (Networking.IsOwner(gameObject) && !Mathf.Approximately(targetEngineOutput, EngineOutput)) 
        {
            //network budget. i hate this shit.
            if (syncTimer < syncTime)
            {
                syncTimer = syncTimer + Time.deltaTime;
            }
            else
            {
                if (!Networking.IsClogged)
                {
                    targetEngineOutput = EngineOutput;
                    RequestSerialization();
                    syncTimer = 0f;
                }
            }
        }

        if (!Networking.IsOwner(gameObject))
        {
            EngineOutput = Mathf.Lerp(EngineOutput, targetEngineOutput, Time.deltaTime * 2);
        }

        if (Vector3.Distance(transform.position, localPlayer.GetPosition()) < CullSound)
        {
            doSounds();
        }

        doAnimations();
        if (Piloting || Passenger)
        {
            DoCanvasses();
        }
    }

    // public void FixedUpdate()
    // {
    //     
    // }

    public void doAnimations()
    {
        if (EngineParam_Output == "") return;
        if (animatorController == null || animatorController.Length <= 0) return;
        foreach (Animator x in animatorController)
        {
            x.SetFloat(EngineParam_Output, EngineOutput);
            if (EngineParam_Throttle.Length > 0)
            {
                x.SetFloat(EngineParam_Throttle, ThrottleInput);
            }
        }
    }

    public void UpdateAnimation(String input, bool val)
    {
        foreach (Animator x in animatorController)
        {
            x.SetBool(input, val);
        }
    }

    public void UpdateAnimation(String input, float val)
    {
        foreach (Animator x in animatorController)
        {
            x.SetFloat(input, val);
        }
    }


    public void doSounds()
    {
        if (SAVSoundController) // priority shit since it's based on sav
        {
            if (PlayerInside && !SAVSoundController.AllDoorsClosed)
            {
                SFEXT_O_CanopyOpen();
            }

            if (!PlayerInside && SAVSoundController.AllDoorsClosed)
            {
                SFEXT_O_CanopyClosed();
            }

            backGroup = SAVSoundController.backGroup;
            frontGroup = SAVSoundController.frontGroup;
        }

        if (EngineStarted || EngineOn)
        {
            PlaneIdlePitch = Mathf.Lerp(PlaneIdlePitch,
                EngineOn ? (EngineOutput - 0.3f) + 1.3f : engineStartupTimer / engineStartupTime,
                EngineOn ? PlaneIdlePitchLerpValueOn * DeltaTime : DeltaTime);
            PlaneIdleVolume = Mathf.Lerp(PlaneIdleVolume, PlaneIdleTargetVolume, PlaneIdleVolLerpValueOn * DeltaTime);
        }
        else
        {
            PlaneThrustVolume = Mathf.Lerp(PlaneThrustVolume, 0, PlaneThrustVolLerpValueOff * DeltaTime);
            PlaneIdlePitch = Mathf.Lerp(PlaneIdlePitch, 0, PlaneIdlePitchLerpValueOff * DeltaTime);
            PlaneIdleVolume = Mathf.Lerp(PlaneIdleVolume, 0, (PlaneIdleVolLerpValueOff * DeltaTime)*2);
        }

        LocalPlayerPos = localPlayer.GetPosition();
        DeltaTime = Time.smoothDeltaTime;
        PlaneIdleVolume = Mathf.Lerp(PlaneIdleVolume, PlaneIdleTargetVolume, PlaneIdleVolLerpValueOn * DeltaTime);

        // if (useSFXSTUDIO)
        // {
        //     Vector3 from = CenterOfMass.forward;
        //     Vector3 to = (CenterOfMass.position - LocalPlayerPos).normalized;
        //     n_angle = 0.5f * Mathf.Abs((Vector3.Dot(to, from) - 1f));
        //     
        //     if (EngineOn || EngineStarted)
        //     {
        //         backGroup = (((Mathf.Pow(0.82f, 2f)) - 2f * n_angle + 1f) * 4f)+ backBoost;
        //         frontGroup = ((0.82f * n_angle + 0.18f) * 4f) + frontBoost;   
        //     }
        //     else
        //     {
        //         backGroup = 0;
        //         frontGroup = 0;
        //     }
        // } 

        float PlaneIdlePitchDopple = PlaneIdlePitch;

        G_PlaneInsidePitch = Mathf.Lerp(G_PlaneInsidePitch, (EngineOutput * .4f) + .8f,
            PlaneInsidePitchLerpValueOn * DeltaTime);

        if (PlayerInside)
        {
            if (Engine)
            {
                Engine.volume = 0f;
            }

            PlaneThrustVolume = Mathf.Lerp(PlaneThrustVolume,
                EngineOutput * PlaneThrustTargetVolume * InVehicleThrustVolumeFactor,
                PlaneThrustVolLerpValueOn * DeltaTime);
            // if (EngineOn)
            // {

            G_PlaneInsideVolume = Mathf.Lerp(G_PlaneInsideVolume, PlaneInsideTargetVolume,
                PlaneInsideVolLerpValueOn * DeltaTime);

            if (Engine_Inside && !EngineHighRPM_Inside)
            {
                if (EngineOn || EngineStarted)
                {
                    Engine_Inside.pitch = useSFXSTUDIO
                        ? Mathf.Lerp(Engine_Inside.pitch,
                            EngineOn ? 0.382f * G_PlaneInsidePitch + 1 : engineStartupTimer / engineStartupTime,
                            EngineOn ? PlaneInsideVolLerpValueOn * DeltaTime : DeltaTime)
                        : Mathf.Lerp(Engine_Inside.pitch, (EngineOutput * .4f) + .8f,
                            PlaneInsideVolLerpValueOn * DeltaTime);
                    Engine_Inside.volume = useSFXSTUDIO
                        ? Mathf.Lerp(Engine_Inside.volume,
                            EngineOutput >= 0.5f ? 1f - Mathf.Pow(2 * G_PlaneInsideVolume - 1f, 2f) : 1,
                            PlaneInsideVolLerpValueOn * DeltaTime)
                        : Mathf.Lerp(Engine_Inside.volume, PlaneInsideTargetVolume,
                            PlaneInsideVolLerpValueOn * DeltaTime);
                }
                else
                {
                    Engine_Inside.pitch = Mathf.Lerp(Engine_Inside.pitch, 0, PlaneIdlePitchLerpValueOff * DeltaTime);
                    Engine_Inside.volume =
                        Mathf.Lerp(Engine_Inside.volume, 0, PlaneIdlePitchLerpValueOff * DeltaTime);
                }
            }

            if (Engine_Inside && EngineHighRPM_Inside)
            {
                if (EngineOn || EngineStarted)
                {
                    Engine_Inside.pitch = useSFXSTUDIO
                        ? Mathf.Lerp(G_PlaneInsidePitch,
                            EngineOn ? (0.382f * EngineOutput + 1+ (EngineOutput * targetPitch_inside)) : (EngineOutput * .4f) + .8f,
                            PlaneInsideVolLerpValueOn * DeltaTime)
                        : Mathf.Lerp(G_PlaneInsidePitch, (EngineOutput * .4f) + .8f,
                            PlaneInsideVolLerpValueOn * DeltaTime);
                    EngineHighRPM_Inside.pitch = HighRPMSinglePitch
                        ? 1
                        : Mathf.Lerp(EngineHighRPM_Inside.pitch, (EngineOutput * .4f) + .8f,
                            PlaneInsideVolLerpValueOn * DeltaTime);

                    Engine_Inside.volume = useSFXSTUDIO
                        ? Mathf.Lerp(Engine_Inside.volume,
                            EngineOn
                                ? (EngineOutput >= 0.5f ? 1f - Mathf.Pow(2 * EngineOutput - 1f, 2f) : 1)
                                : PlaneInsideTargetVolume, PlaneInsideVolLerpValueOn * DeltaTime)
                        : Mathf.Lerp(-EngineHighRPM_Inside.volume + 1, PlaneInsideTargetVolume,
                            PlaneInsideVolLerpValueOn * DeltaTime);
                    EngineHighRPM_Inside.volume = useSFXSTUDIO
                        ? Mathf.Lerp(EngineHighRPM_Inside.volume, EngineOutput, PlaneInsideVolLerpValueOn * DeltaTime)
                        : Mathf.Lerp(EngineHighRPM_Inside.volume, (EngineOutput * .8f),
                            PlaneInsideVolLerpValueOn * DeltaTime); // will base it on planeinside lerper     
                }
                else
                {
                    Engine_Inside.pitch = Mathf.Lerp(Engine_Inside.pitch, 0, PlaneIdlePitchLerpValueOff * DeltaTime);
                    Engine_Inside.volume =
                        Mathf.Lerp(Engine_Inside.volume, 0, PlaneIdlePitchLerpValueOff * DeltaTime);
                }
            }
            // PlaneThrustVolume = Mathf.Lerp(PlaneThrustVolume, EngineOutput * PlaneThrustTargetVolume * PlayerInsideThrustVolumeFactor, PlaneThrustVolLerpValueOn * DeltaTime);


            // }
        }
        else
        {
            PlaneThrustVolume = Mathf.Lerp(PlaneThrustVolume, EngineOutput * PlaneThrustTargetVolume,
                PlaneThrustVolLerpValueOn * DeltaTime);
            if (Engine)
            {
                Engine.volume = useSFXSTUDIO
                    ? Mathf.Lerp(Engine.volume,
                        EngineOn
                            ? (EngineOutput >= 0.5f ? 1 - Mathf.Pow(2 * EngineOutput - 1, 2) : 1)
                            : PlaneIdleVolume, 30f * DeltaTime)
                    :
                    !EngineHighRPM
                        ?
                        Mathf.Lerp(Engine.volume, -(PlaneIdleVolume * EngineOutput) + PlaneIdleVolume, 30f * DeltaTime)
                        : Mathf.Lerp(Engine.volume, PlaneIdleVolume, 30f * DeltaTime);
                Engine.pitch = useSFXSTUDIO
                    ? Mathf.Lerp(Engine.pitch, EngineOn ? (0.382f * EngineOutput + 1f + (EngineOutput*targetPitch_outside)) : PlaneIdlePitchDopple,
                        30f * DeltaTime)
                    : Mathf.Lerp(Engine.pitch, PlaneIdlePitchDopple, 30f * DeltaTime);
            }

            if (EngineFront)
            {
                EngineFront.volume = useSFXSTUDIO
                    ? Mathf.Lerp(EngineFront.volume,
                        EngineOn
                            ? (EngineOutput >= 0.5f ? 1 - Mathf.Pow(2 * EngineOutput - 1, 2) : 1) * frontGroup
                            : PlaneIdleVolume, 30f * DeltaTime)
                    :
                    !EngineHighRPM
                        ?
                        Mathf.Lerp(EngineFront.volume, -(PlaneIdleVolume * EngineOutput) + PlaneIdleVolume,
                            30f * DeltaTime)
                        : Mathf.Lerp(EngineFront.volume, PlaneIdleVolume, 30f * DeltaTime);
                EngineFront.pitch = Mathf.Lerp(EngineFront.pitch,
                    EngineOn ? (0.382f * EngineOutput + 1f) : PlaneIdlePitchDopple,
                    30f * DeltaTime);
            }

            if (EngineBack)
            {
                EngineBack.volume = Mathf.Lerp(EngineBack.volume,
                    (1.5f * Math.Min(0.95f, EngineOutput) + 1) * backGroup, 30f * DeltaTime);
                EngineBack.pitch = Mathf.Lerp(EngineBack.pitch, PlaneIdlePitchDopple, 30f * DeltaTime);
            }

            if (EngineHighRPM)
            {
                EngineHighRPM.volume = (!PlayerInside || !DoorsClosed)
                    ? Mathf.Lerp(EngineHighRPM.volume, (EngineOutput * PlaneIdleVolume), 30f * DeltaTime)
                    : 0;
                EngineHighRPM.pitch = 1;
            }

            if (EngineHighRPMFront)
            {
                EngineHighRPMFront.volume = (!PlayerInside || !DoorsClosed)
                    ? Mathf.Lerp(EngineHighRPMFront.volume, (EngineOutput * PlaneIdleVolume) *
                                                            (frontGroup * 2f), 30f * DeltaTime)
                    : 0;
                EngineHighRPMFront.pitch = 1;
            }

            if (EngineHighRPMBack)
            {
                EngineHighRPMBack.volume = (!PlayerInside || !DoorsClosed)
                    ? Mathf.Lerp(EngineHighRPMBack.volume, (EngineOutput * PlaneIdleVolume) *
                                                           (backGroup * 2f), 30f * DeltaTime)
                    : 0;
                EngineHighRPMBack.pitch = 1;
            }

            if (Thrust)
            {
                Thrust.volume = PlaneThrustVolume;
                Thrust.pitch = Mathf.Lerp(Thrust.pitch, PlaneThrustPitch, 30f * DeltaTime);
            }
        }
    }

    public void fuelEvents()
    {
        if (Fuel < 0)
        {
            EngineStarted = false;
            EngineOn = false;
        }

        if (SAVObject.Fuel < 0)
        {
            EngineOn = false;
            EngineStarted = false;
        }

        if (EngineOn)
        {
            Vector2 Throttles = UnpackThrottles(ThrottleInput);
            Fuel = Mathf.Max(Fuel -
                             ((Mathf.Max(Throttles.x, MinFuelConsumption) * FuelConsumption)
                              + (Throttles.y * FuelConsumptionAB))
                             * Time.deltaTime, 0);
            if (Mathf.RoundToInt(Fuel)!=Mathf.RoundToInt(_prefFuel))
            {
                _prefFuel = Fuel;
            }
        }

        if (HasAfterburner)
        {
            if (EngineOutput > afterburnerPoint && !AfterburnerOn)
            {
                SendCustomNetworkEvent(NetworkEventTarget.All, nameof(CompressionStallEffects));
                AfterburnerOn = true;
            }
            else if (AfterburnerOn && EngineOutput <= afterburnerPoint)
            {
                AfterburnerOn = false;
            }
        }
    }

    public float RPMLower;
    public float RPMMax;
    private float lastRPM;
    public float TempLower;
    public float TempMax;
    private float TempTemp;

    public void DoCanvasses()
    {
        if (FuelConsumptionText != null && FuelConsumptionText.Length > 0)
        {
            consumptionRate = Mathf.Lerp(MinFuelConsumption, FuelConsumption,
                EngineOutput);
            if (AfterburnerOn)
            {
                consumptionRate = FuelConsumptionAB;
            }

            tempFuelConsumption = Mathf.Lerp(tempFuelConsumption,
                ((consumptionRate * FuelUpperLimit) / 60f) * fuelConsumptionMultiplier,
                EngineOn ? Time.deltaTime : engineStartupTimer / engineStartupTime);
            fuelconsumptionOutput = Mathf.Lerp(fuelconsumptionOutput,
                EngineStarted ? tempFuelConsumption : 0, Time.deltaTime);

            foreach (Text xx in FuelConsumptionText)
            {
                xx.text = Mathf.RoundToInt(fuelconsumptionOutput) + "";
            }
        }

        if (RPMText != null)
        {
            float tempRPM = EngineOutput;
            float mappedValue = Mathf.Lerp(RPMLower, RPMMax, EngineOn ? tempRPM : 0);
            rpmoutputa = Mathf.Lerp(rpmoutputa, EngineStarted || EngineOn ? mappedValue : 0,
                EngineOn ? Time.deltaTime : engineStartupTimer / engineStartupTime);
            rpmoutput = Mathf.Lerp(rpmoutput, EngineStarted ? rpmoutputa : 0, Time.deltaTime);
            // if (tempRPM != lastRPM)
            // {
            foreach (var x in RPMText)
            {
                // x.text = "" + (tempRPM + rpmOffset);
                x.text = "" + Mathf.RoundToInt(rpmoutput);
            }
            // }

            lastRPM = rpmoutputa;
        }

        if (TemperatureText != null && TemperatureText.Length > 0)
        {
            TempTemp = Mathf.Lerp(TempLower, TempMax, EngineOutput);
            tempOutput = Mathf.Lerp(tempOutput, EngineOn ? TempTemp : 0,
                EngineOn ? Time.deltaTime : engineStartupTimer / engineStartupTime);
            foreach (var x in TemperatureText)
            {
                x.text = "" + Mathf.RoundToInt(tempOutput);
            }
        }

        if (FuelText != null && FuelText.Length > 0)
        {
            fuelNormalize = Fuel / MaxFuel;
            float mappedValue = Mathf.Lerp(FuelLowerLimit, FuelUpperLimit, fuelNormalize);

            foreach (Text xx in FuelText)
            {
                xx.text = Mathf.RoundToInt((mappedValue)) + "";
            }
        }
    }

    public Vector2 UnpackThrottles(float Throttle)
    {
        //x = throttle amount (0-1), y = afterburner amount (0-1)
        return new Vector2(Mathf.Min(Throttle, ThrottleAfterburnerPoint) * ThrottleNormalizer,
            Mathf.Max((Mathf.Max(Throttle, ThrottleAfterburnerPoint) - ThrottleAfterburnerPoint) * ABNormalizer, 0));
    }
}
