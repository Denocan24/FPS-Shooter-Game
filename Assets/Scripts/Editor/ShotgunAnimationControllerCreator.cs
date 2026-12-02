using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Animations;
using System.IO;

public static class ShotgunAnimationControllerCreator
{
    public const string ControllerPath = "Assets/Animations/Shotgun/Shotgun_AnimatorController.controller";

    [MenuItem("Tools/FPS Shooter/Create Shotgun Animator Controller")]
    public static AnimatorController CreateController()
    {
        string dir = Path.GetDirectoryName(ControllerPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

        // Parametreler
        controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsRunning", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsCrouching", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsAirborne", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsAiming", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Fire", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Reload", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("ReloadEmpty", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Draw", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Pump", AnimatorControllerParameterType.Trigger);

        // Animasyon klipleri
        string animFolder = "Assets/Resources/GLASSOFCOINS - FPS low poly fps/shotgun1/shotgun1_anim/";
        AnimationClip idleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(animFolder + "shotgun1_hands_Idle_shotgun1.anim");
        AnimationClip runClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(animFolder + "shotgun1_hands_Run_shotgun1.anim");
        AnimationClip fireClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(animFolder + "shotgun1_hands_Fire_shotgun1.anim");
        AnimationClip reloadClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(animFolder + "shotgun1_hands_ReloadNoAmmo_shotgun1.anim");
        AnimationClip pumpClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(animFolder + "shotgun1_hands_ThrowSlideBack_shotgun1.anim");
        AnimationClip aimIdleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(animFolder + "shotgun1_hands_AimIdle_shotgun1.anim");
        AnimationClip drawClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(animFolder + "shotgun1_hands_draw_shotgun1.anim");

        AnimatorStateMachine rootStateMachine = controller.layers[0].stateMachine;

        // States
        AnimatorState idleState = rootStateMachine.AddState("Idle");
        idleState.motion = idleClip;

        AnimatorState runState = rootStateMachine.AddState("Run");
        runState.motion = runClip;

        AnimatorState aimIdleState = rootStateMachine.AddState("AimIdle");
        aimIdleState.motion = aimIdleClip;

        AnimatorState drawState = rootStateMachine.AddState("Draw");
        drawState.motion = drawClip;

        AnimatorState fireState = rootStateMachine.AddState("Fire");
        fireState.motion = fireClip;

        AnimatorState reloadState = rootStateMachine.AddState("Reload");
        reloadState.motion = reloadClip;

        AnimatorState pumpState = rootStateMachine.AddState("Pump");
        pumpState.motion = pumpClip;

        rootStateMachine.defaultState = idleState;

        // Idle <-> Run
        AnimatorStateTransition toRun = idleState.AddTransition(runState);
        toRun.AddCondition(AnimatorConditionMode.If, 0, "IsRunning");
        toRun.hasExitTime = false;
        toRun.duration = 0.15f;

        AnimatorStateTransition fromRun = runState.AddTransition(idleState);
        fromRun.AddCondition(AnimatorConditionMode.IfNot, 0, "IsRunning");
        fromRun.hasExitTime = false;
        fromRun.duration = 0.2f;

        // Idle <-> AimIdle
        AnimatorStateTransition toAim = idleState.AddTransition(aimIdleState);
        toAim.AddCondition(AnimatorConditionMode.If, 0, "IsAiming");
        toAim.hasExitTime = false;
        toAim.duration = 0.12f;

        AnimatorStateTransition fromAim = aimIdleState.AddTransition(idleState);
        fromAim.AddCondition(AnimatorConditionMode.IfNot, 0, "IsAiming");
        fromAim.hasExitTime = false;
        fromAim.duration = 0.12f;

        // AnyState -> Draw
        AnimatorStateTransition anyToDraw = rootStateMachine.AddAnyStateTransition(drawState);
        anyToDraw.AddCondition(AnimatorConditionMode.If, 0, "Draw");
        anyToDraw.hasExitTime = false;
        anyToDraw.duration = 0.05f;
        anyToDraw.canTransitionToSelf = true;

        AnimatorStateTransition drawToIdle = drawState.AddTransition(idleState);
        drawToIdle.hasExitTime = true;
        drawToIdle.exitTime = 0.9f;
        drawToIdle.duration = 0.15f;

        // AnyState -> Fire
        AnimatorStateTransition anyToFire = rootStateMachine.AddAnyStateTransition(fireState);
        anyToFire.AddCondition(AnimatorConditionMode.If, 0, "Fire");
        anyToFire.hasExitTime = false;
        anyToFire.duration = 0.02f;
        anyToFire.canTransitionToSelf = true;

        AnimatorStateTransition fireToIdle = fireState.AddTransition(idleState);
        fireToIdle.hasExitTime = true;
        fireToIdle.exitTime = 0.9f;
        fireToIdle.duration = 0.12f;

        // AnyState -> Reload (fişek sürme)
        AnimatorStateTransition anyToReload = rootStateMachine.AddAnyStateTransition(reloadState);
        anyToReload.AddCondition(AnimatorConditionMode.If, 0, "Reload");
        anyToReload.hasExitTime = false;
        anyToReload.duration = 0.06f;
        anyToReload.canTransitionToSelf = true;

        AnimatorStateTransition reloadToIdle = reloadState.AddTransition(idleState);
        reloadToIdle.hasExitTime = true;
        reloadToIdle.exitTime = 0.92f;
        reloadToIdle.duration = 0.12f;

        // AnyState -> Pump (kurma kolu / pompalama)
        AnimatorStateTransition anyToPump = rootStateMachine.AddAnyStateTransition(pumpState);
        anyToPump.AddCondition(AnimatorConditionMode.If, 0, "Pump");
        anyToPump.hasExitTime = false;
        anyToPump.duration = 0.05f;
        anyToPump.canTransitionToSelf = true;

        AnimatorStateTransition pumpToIdle = pumpState.AddTransition(idleState);
        pumpToIdle.hasExitTime = true;
        pumpToIdle.exitTime = 0.92f;
        pumpToIdle.duration = 0.12f;

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("Shotgun Animator Controller successfully created at " + ControllerPath);
        return controller;
    }
}
#endif
