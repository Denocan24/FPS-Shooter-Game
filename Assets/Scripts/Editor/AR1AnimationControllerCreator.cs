using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Animations;

public static class AR1AnimationControllerCreator
{
    public const string ControllerPath = "Assets/Animations/AR1/AR1_AnimatorController.controller";

    [MenuItem("Tools/FPS Shooter/Create AR1 Animator Controller")]
    public static AnimatorController CreateController()
    {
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
        string animFolder = "Assets/Resources/GLASSOFCOINS - FPS low poly fps/ar1(automatic rifle)/ar1(automatic rifle)_anim/";
        AnimationClip idleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(animFolder + "ar1(automatic rifle)_hands_Idle_ar1(automatic rifle).anim");
        AnimationClip runClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(animFolder + "ar1(automatic rifle)_hands_Run_ar1(automatic rifle).anim");
        AnimationClip fireClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(animFolder + "ar1(automatic rifle)_hands_Fire_ar1(automatic rifle).anim");
        AnimationClip reloadClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(animFolder + "ar1(automatic rifle)_hands_Reload_ar1(automatic rifle).anim");
        AnimationClip reloadEmptyClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(animFolder + "ar1(automatic rifle)_hands_ReloadNoAmmo_ar1(automatic rifle).anim");
        AnimationClip aimIdleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(animFolder + "ar1(automatic rifle)_hands_AimIdle_ar1(automatic rifle).anim");
        AnimationClip drawClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(animFolder + "ar1(automatic rifle)_hands_draw_ar1(automatic rifle).anim");

        AnimatorStateMachine rootStateMachine = controller.layers[0].stateMachine;

        // States
        AnimatorState idleState = rootStateMachine.AddState("Idle");
        idleState.motion = idleClip;

        AnimatorState aimIdleState = rootStateMachine.AddState("AimIdle");
        aimIdleState.motion = aimIdleClip;

        AnimatorState drawState = rootStateMachine.AddState("Draw");
        drawState.motion = drawClip;

        AnimatorState runState = rootStateMachine.AddState("Run");
        runState.motion = runClip;

        AnimatorState fireState = rootStateMachine.AddState("Fire");
        fireState.motion = fireClip;

        AnimatorState reloadState = rootStateMachine.AddState("Reload");
        reloadState.motion = reloadClip;

        AnimatorState reloadEmptyState = rootStateMachine.AddState("ReloadEmpty");
        reloadEmptyState.motion = reloadEmptyClip;

        // Default state
        rootStateMachine.defaultState = idleState;

        // Transitions: Idle <-> Run
        AnimatorStateTransition toRun = idleState.AddTransition(runState);
        toRun.AddCondition(AnimatorConditionMode.If, 0, "IsRunning");
        toRun.hasExitTime = false;
        toRun.duration = 0.15f;

        AnimatorStateTransition fromRun = runState.AddTransition(idleState);
        fromRun.AddCondition(AnimatorConditionMode.IfNot, 0, "IsRunning");
        fromRun.hasExitTime = false;
        fromRun.duration = 0.2f;

        // Transitions: Idle <-> AimIdle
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

        // Fire -> Idle
        AnimatorStateTransition fireToIdle = fireState.AddTransition(idleState);
        fireToIdle.hasExitTime = true;
        fireToIdle.exitTime = 0.8f;
        fireToIdle.duration = 0.1f;

        // AnyState -> Reload
        AnimatorStateTransition anyToReload = rootStateMachine.AddAnyStateTransition(reloadState);
        anyToReload.AddCondition(AnimatorConditionMode.If, 0, "Reload");
        anyToReload.hasExitTime = false;
        anyToReload.duration = 0.1f;
        anyToReload.canTransitionToSelf = false;

        AnimatorStateTransition reloadToIdle = reloadState.AddTransition(idleState);
        reloadToIdle.hasExitTime = true;
        reloadToIdle.exitTime = 0.95f;
        reloadToIdle.duration = 0.15f;

        // AnyState -> ReloadEmpty
        AnimatorStateTransition anyToReloadEmpty = rootStateMachine.AddAnyStateTransition(reloadEmptyState);
        anyToReloadEmpty.AddCondition(AnimatorConditionMode.If, 0, "ReloadEmpty");
        anyToReloadEmpty.hasExitTime = false;
        anyToReloadEmpty.duration = 0.1f;
        anyToReloadEmpty.canTransitionToSelf = false;

        AnimatorStateTransition reloadEmptyToIdle = reloadEmptyState.AddTransition(idleState);
        reloadEmptyToIdle.hasExitTime = true;
        reloadEmptyToIdle.exitTime = 0.95f;
        reloadEmptyToIdle.duration = 0.15f;

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("AR1 Animator Controller successfully created at " + ControllerPath);
        return controller;
    }
}
#endif
