using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Animations;
using System.IO;

public static class PistolAnimationControllerCreator
{
    public const string ControllerPath = "Assets/Resources/Animations/Pistol/Pistol_AnimatorController.controller";

    [MenuItem("Tools/FPS Shooter/Create Pistol Animator Controller")]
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

        // Animasyon klipleri
        string animFolder = "Assets/Resources/GLASSOFCOINS - FPS low poly fps/pistol1/pistol1_anim/";
        AnimationClip idleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(animFolder + "pistol1_hands_Idle_pistol1.anim");
        AnimationClip runClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(animFolder + "pistol1_hands_Run_pistol1.anim");
        AnimationClip fireClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(animFolder + "pistol1_hands_Fire_pistol1.anim");
        AnimationClip reloadClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(animFolder + "pistol1_hands_Reload_pistol1.anim");
        AnimationClip reloadEmptyClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(animFolder + "pistol1_hands_ReloadNoAmmo_pistol1.anim");
        AnimationClip aimIdleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(animFolder + "pistol1_hands_AimIdle_pistol1.anim");
        AnimationClip drawClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(animFolder + "pistol1_hands_draw_pistol1.anim");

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

        AnimatorState reloadEmptyState = rootStateMachine.AddState("ReloadEmpty");
        reloadEmptyState.motion = reloadEmptyClip;

        rootStateMachine.defaultState = idleState;

        // Idle <-> Run
        AnimatorStateTransition toRun = idleState.AddTransition(runState);
        toRun.AddCondition(AnimatorConditionMode.If, 0, "IsRunning");
        toRun.hasExitTime = false;
        toRun.duration = 0.12f;

        AnimatorStateTransition fromRun = runState.AddTransition(idleState);
        fromRun.AddCondition(AnimatorConditionMode.IfNot, 0, "IsRunning");
        fromRun.hasExitTime = false;
        fromRun.duration = 0.18f;

        // Idle <-> AimIdle
        AnimatorStateTransition toAim = idleState.AddTransition(aimIdleState);
        toAim.AddCondition(AnimatorConditionMode.If, 0, "IsAiming");
        toAim.hasExitTime = false;
        toAim.duration = 0.1f;

        AnimatorStateTransition fromAim = aimIdleState.AddTransition(idleState);
        fromAim.AddCondition(AnimatorConditionMode.IfNot, 0, "IsAiming");
        fromAim.hasExitTime = false;
        fromAim.duration = 0.1f;

        // AnyState -> Draw
        AnimatorStateTransition anyToDraw = rootStateMachine.AddAnyStateTransition(drawState);
        anyToDraw.AddCondition(AnimatorConditionMode.If, 0, "Draw");
        anyToDraw.hasExitTime = false;
        anyToDraw.duration = 0.05f;
        anyToDraw.canTransitionToSelf = true;

        AnimatorStateTransition drawToIdle = drawState.AddTransition(idleState);
        drawToIdle.hasExitTime = true;
        drawToIdle.exitTime = 0.9f;
        drawToIdle.duration = 0.12f;

        // AnyState -> Fire
        AnimatorStateTransition anyToFire = rootStateMachine.AddAnyStateTransition(fireState);
        anyToFire.AddCondition(AnimatorConditionMode.If, 0, "Fire");
        anyToFire.hasExitTime = false;
        anyToFire.duration = 0.02f;
        anyToFire.canTransitionToSelf = true;

        AnimatorStateTransition fireToIdle = fireState.AddTransition(idleState);
        fireToIdle.hasExitTime = true;
        fireToIdle.exitTime = 0.8f;
        fireToIdle.duration = 0.1f;

        // AnyState -> Reload
        AnimatorStateTransition anyToReload = rootStateMachine.AddAnyStateTransition(reloadState);
        anyToReload.AddCondition(AnimatorConditionMode.If, 0, "Reload");
        anyToReload.hasExitTime = false;
        anyToReload.duration = 0.08f;
        anyToReload.canTransitionToSelf = false;

        AnimatorStateTransition reloadToIdle = reloadState.AddTransition(idleState);
        reloadToIdle.hasExitTime = true;
        reloadToIdle.exitTime = 0.95f;
        reloadToIdle.duration = 0.12f;

        // AnyState -> ReloadEmpty
        AnimatorStateTransition anyToReloadEmpty = rootStateMachine.AddAnyStateTransition(reloadEmptyState);
        anyToReloadEmpty.AddCondition(AnimatorConditionMode.If, 0, "ReloadEmpty");
        anyToReloadEmpty.hasExitTime = false;
        anyToReloadEmpty.duration = 0.08f;
        anyToReloadEmpty.canTransitionToSelf = false;

        AnimatorStateTransition reloadEmptyToIdle = reloadEmptyState.AddTransition(idleState);
        reloadEmptyToIdle.hasExitTime = true;
        reloadEmptyToIdle.exitTime = 0.95f;
        reloadEmptyToIdle.duration = 0.12f;

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("Pistol Animator Controller successfully created at " + ControllerPath);
        return controller;
    }
}
#endif
