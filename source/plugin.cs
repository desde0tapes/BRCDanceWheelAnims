using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Bootstrap;
using Reptile;
using HarmonyLib;
using UnityEngine;
using System;
using System.Collections.Generic;
using System.Reflection;
namespace BRCDanceWheelAnims
{
    [BepInPlugin("com.desdezerotapes.brcdancewheelanims", "BRC Dance Wheel Anims", "1.3.4")]
    [BepInDependency("com.Dragsun.BunchOfEmotes", BepInDependency.DependencyFlags.SoftDependency)]
    public class BRCDanceWheelAnimsPlugin : BaseUnityPlugin
    {
        public static ManualLogSource Log;
        private static readonly Harmony Harmony = new Harmony("com.desdezerotapes.brcdancewheelanims");
        public static ConfigEntry<bool> EnableMod;
        // Dance wheel slots
        public static ConfigEntry<string> TopRockAnim;
        public static ConfigEntry<string> PoppingAnim;
        public static ConfigEntry<string> HouseDanceAnim;
        public static ConfigEntry<string> BreakingAnim;
        public static ConfigEntry<string> HiphopAnim;
        public static ConfigEntry<string> LockingAnim;
        // Spray and phone only affect IK arm bones, not breakout inputs.
        public enum BreakoutInput
        {
            None, Move, Jump, Trick, Slide, Boost, SwitchStyle
        }
        // Breakout button fields, including inherited members
        private static readonly string[] ButtonFieldNames =
        {
            "jumpButtonNew", "jumpButtonHeld", "trick1ButtonNew", "trick2ButtonNew", "trick3ButtonNew",
            "trickButton1New", "trickButton2New", "trickButton3New", "trickButtonNew", "slideButtonNew", "slideButtonHeld",
            "boostButtonNew", "boostButtonHeld", "switchStyleButtonNew", "switchMoveStyleButtonNew",
            "moveStyleButtonNew", "equipButtonNew"
        };
        private static readonly string[] MoveFieldNames =
        {
            "moveInput", "rawMoveInput", "inputDirection"
        };
        private static readonly List<MemberInfo> JumpInputs = new List<MemberInfo>(), TrickInputs = new List<MemberInfo>(),
            SlideInputs = new List<MemberInfo>(), BoostInputs = new List<MemberInfo>(),
            StyleInputs = new List<MemberInfo>(), MoveInputs = new List<MemberInfo>();
        private static bool inputFieldsResolved = false;
        // Input member that triggered the last release (logged on release)
        public static string LastTrigger = "";
        private void Awake()
        {
            Log = Logger;
            // Configs
            EnableMod = Config.Bind("General", "Enable", true, "Enable or disable BRCDanceWheelAnims.");
            TopRockAnim = Config.Bind("Dance Wheel Animations", "TOPROCK", "toprock", "Custom animation name or BOE emote for Slot 1 (Top Rock).");
            PoppingAnim = Config.Bind("Dance Wheel Animations", "POPPING", "popping", "Custom animation name or BOE emote for Slot 2 (Popping).");
            HouseDanceAnim = Config.Bind("Dance Wheel Animations", "HOUSEDANCE", "housedance", "Custom animation name or BOE emote for Slot 3 (House Dance).");
            BreakingAnim = Config.Bind("Dance Wheel Animations", "BREAKING", "breaking", "Custom animation name or BOE emote for Slot 4 (Breaking).");
            HiphopAnim = Config.Bind("Dance Wheel Animations", "HIPHOP", "hiphop", "Custom animation name or BOE emote for Slot 5 (Hip Hop).");
            LockingAnim = Config.Bind("Dance Wheel Animations", "LOCKING", "locking", "Custom animation name or BOE emote for Slot 6 (Locking).");
            // Bunch of emotes integration
            BunchOfEmotesSupport.Initialize();
            // Harmony patches
            Harmony.PatchAll();
            Logger.LogInfo("BRCDanceWheelAnims v1.3.4 loaded successfully by desdezerotapes.");
        }
        // Check breakout inputs and maintain held pose after animator evaluation
        private void LateUpdate()
        {
            DanceHold.Tick();
        }
        public static int ResolveAnimationHash(string animString)
        {
            if (string.IsNullOrWhiteSpace(animString))
                return Animator.StringToHash("idle");
            animString = animString.Trim();
            if (BunchOfEmotesSupport.Installed)
            {
                if (BunchOfEmotesSupport.TryGetGameAnimationForCustomAnimation(animString, out int boeGameAnim))
                    return boeGameAnim;
            }
            int hash = Animator.StringToHash(animString);
            if (hash != 0) return hash;
            return Animator.StringToHash(animString.ToLowerInvariant());
        }
        // True when the slot uses a custom animation override
        public static bool IsCustomDanceAnimation(int danceNumber)
        {
            switch (danceNumber)
            {
                case 0: return IsCustomAnimation(TopRockAnim.Value, "toprock");
                case 1: return IsCustomAnimation(PoppingAnim.Value, "popping");
                case 2: return IsCustomAnimation(HouseDanceAnim.Value, "housedance");
                case 3: return IsCustomAnimation(BreakingAnim.Value, "breaking");
                case 4: return IsCustomAnimation(HiphopAnim.Value, "hiphop");
                case 5: return IsCustomAnimation(LockingAnim.Value, "locking");
                default: return false;
            }
        }
        private static bool IsCustomAnimation(string configuredAnimation, string vanillaAnimation)
        {
            if (string.IsNullOrWhiteSpace(configuredAnimation))
                return false;
            return ResolveAnimationHash(configuredAnimation) != Animator.StringToHash(vanillaAnimation);
        }
        public static MemberInfo FindInstanceMember(Type type, string name)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (Type current = type; current != null; current = current.BaseType)
            {
                FieldInfo field = current.GetField(name, flags);
                if (field != null) return field;
                PropertyInfo property = current.GetProperty(name, flags);
                if (property != null && property.GetIndexParameters().Length == 0 && property.GetGetMethod(true) != null)
                    return property;
            }
            return null;
        }
        public static object ReadMember(MemberInfo member, object instance)
        {
            if (member == null || instance == null) return null;
            FieldInfo field = member as FieldInfo;
            if (field != null) return field.GetValue(instance);
            PropertyInfo property = member as PropertyInfo;
            if (property != null && property.GetIndexParameters().Length == 0)
                return property.GetValue(instance, null);
            return null;
        }
        /// <summary>Finds a Player method matching name and first parameter type to avoid overload ambiguity.</summary>
        public static MethodBase FindPlayerMethod(string name, Type firstParameter)
        {
            foreach (MethodInfo m in typeof(Reptile.Player).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                ParameterInfo[] ps = m.GetParameters();
                if (m.Name == name && ps.Length > 0 && ps[0].ParameterType == firstParameter)
                    return m;
            }
            return null;
        }
        /// <summary>Finds the player's character visual animator, falling back to any child animator.</summary>
        public static Animator FindPlayerAnimator(Player player)
        {
            if (player == null) return null;
            Animator found = null;
            try
            {
                Component visual = ReadMember(FindInstanceMember(typeof(Reptile.Player), "characterVisual"), player) as Component;
                if (visual != null) found = visual.GetComponentInChildren<Animator>();
                if (found == null) found = player.GetComponentInChildren<Animator>();
            }
            catch (Exception ex)
            {
                Log.LogWarning("Could not locate player animator: " + ex.Message);
            }
            return found;
        }
        private static void AddInputMember(Type type, string name)
        {
            MemberInfo member = FindInstanceMember(type, name);
            if (member == null) return;
            Type memberType = member is FieldInfo ? ((FieldInfo)member).FieldType : ((PropertyInfo)member).PropertyType;
            if (memberType != typeof(bool)) return;
            string lower = name.ToLowerInvariant();
            if (lower.Contains("jump")) AddUnique(JumpInputs, member);
            else if (lower.Contains("trick")) AddUnique(TrickInputs, member);
            else if (lower.Contains("slide")) AddUnique(SlideInputs, member);
            else if (lower.Contains("boost")) AddUnique(BoostInputs, member);
            else if (lower.Contains("style") || lower.Contains("equip")) AddUnique(StyleInputs, member);
            // Ignore spray, phone, dance, pause, etc.
        }
        private static void AddUnique(List<MemberInfo> list, MemberInfo member)
        {
            if (!list.Contains(member)) list.Add(member);
        }
        /// <summary>Resolves player input members once across base types; required to safely hold custom dances.</summary>
        public static bool HasInputSources()
        {
            if (!inputFieldsResolved)
            {
                inputFieldsResolved = true;
                Type playerType = typeof(Reptile.Player);
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                foreach (string name in ButtonFieldNames)
                    AddInputMember(playerType, name);
                foreach (string name in MoveFieldNames)
                {
                    MemberInfo member = FindInstanceMember(playerType, name);
                    if (member == null) continue;
                    Type memberType = member is FieldInfo ? ((FieldInfo)member).FieldType : ((PropertyInfo)member).PropertyType;
                    if (memberType == typeof(Vector2) || memberType == typeof(Vector3))
                        AddUnique(MoveInputs, member);
                }
                for (Type current = playerType; current != null; current = current.BaseType)
                {
                    foreach (FieldInfo field in current.GetFields(flags))
                    {
                        if (field.FieldType == typeof(bool) && field.Name.IndexOf("button", StringComparison.OrdinalIgnoreCase) >= 0)
                            AddInputMember(playerType, field.Name);
                    }
                    foreach (PropertyInfo property in current.GetProperties(flags))
                    {
                        if (property.PropertyType == typeof(bool) && property.GetIndexParameters().Length == 0 &&
                            property.Name.IndexOf("button", StringComparison.OrdinalIgnoreCase) >= 0)
                            AddInputMember(playerType, property.Name);
                    }
                }
                Log.LogInfo("Dance hold input sources: Jump=" + JumpInputs.Count + ", Trick=" + TrickInputs.Count +
                    ", Slide=" + SlideInputs.Count + ", Boost=" + BoostInputs.Count + ", Style=" + StyleInputs.Count +
                    ", Move=" + MoveInputs.Count + ".");
                if (JumpInputs.Count + TrickInputs.Count + SlideInputs.Count + BoostInputs.Count +
                    StyleInputs.Count + MoveInputs.Count == 0)
                    Log.LogWarning("No player input fields found - custom dances will end like vanilla dances.");
            }
            return JumpInputs.Count + TrickInputs.Count + SlideInputs.Count + BoostInputs.Count +
                   StyleInputs.Count + MoveInputs.Count > 0;
        }
        private static bool AnyPressed(List<MemberInfo> members, object player)
        {
            foreach (MemberInfo member in members)
            {
                try
                {
                    object value = ReadMember(member, player);
                    if (value is bool pressed && pressed) { LastTrigger = member.Name; return true; }
                }
                catch (Exception ex)
                {
                    Log.LogWarning("Could not read input member " + member.Name + ": " + ex.Message);
                }
            }
            return false;
        }
        /// <summary>Returns true if breakout input or stick movement is active, outputting the breakout action.</summary>
        public static bool PlayerWantsToMove(object player) { BreakoutInput ignored; return PlayerWantsToMove(player, out ignored); }
        public static bool PlayerWantsToMove(object player, out BreakoutInput action)
        {
            action = BreakoutInput.None;
            if (player == null || !HasInputSources()) return false;
            try
            {
                if (AnyPressed(JumpInputs, player)) { action = BreakoutInput.Jump; return true; }
                if (AnyPressed(TrickInputs, player)) { action = BreakoutInput.Trick; return true; }
                if (AnyPressed(SlideInputs, player)) { action = BreakoutInput.Slide; return true; }
                if (AnyPressed(BoostInputs, player)) { action = BreakoutInput.Boost; return true; }
                if (AnyPressed(StyleInputs, player)) { action = BreakoutInput.SwitchStyle; return true; }
                foreach (MemberInfo member in MoveInputs)
                {
                    object value = ReadMember(member, player);
                    if (value is Vector3 v3 && v3.magnitude > 0.3f) { LastTrigger = member.Name; action = BreakoutInput.Move; return true; }
                    if (value is Vector2 v2 && v2.magnitude > 0.3f) { LastTrigger = member.Name; action = BreakoutInput.Move; return true; }
                }
            }
            catch (Exception ex)
            {
                Log.LogError("Failed to read player input: " + ex);
                LastTrigger = "input read error";
                action = BreakoutInput.Move;
                return true;
            }
            return false;
        }
        private static Ability FindPlayerAbility(Player player, params string[] names)
        {
            foreach (string name in names)
            {
                try
                {
                    object value = ReadMember(FindInstanceMember(typeof(Player), name), player);
                    Ability ability = value as Ability;
                    if (ability != null) return ability;
                }
                catch (Exception ex)
                {
                    Log.LogWarning("Could not read player ability " + name + ": " + ex.Message);
                }
            }
            return null;
        }
        /// <summary>Activates the matching ability for a breakout action if available on the player.</summary>
        public static void ActivateBreakoutAbility(Player player, BreakoutInput action)
        {
            if (player == null) return;
            Ability target = null;
            switch (action)
            {
                case BreakoutInput.Trick:
                    target = player.IsGrounded()
                        ? FindPlayerAbility(player, "groundTrickAbility")
                        : FindPlayerAbility(player, "airTrickAbility");
                    break;
                case BreakoutInput.Slide:
                    target = FindPlayerAbility(player, "slideAbility");
                    break;
                case BreakoutInput.Boost:
                    target = FindPlayerAbility(player, "boostAbility", "boostRunAbility");
                    break;
                case BreakoutInput.SwitchStyle:
                    target = FindPlayerAbility(player, "switchMoveStyleAbility", "switchStyleAbility");
                    break;
                case BreakoutInput.Jump:
                    target = FindPlayerAbility(player, "jumpAbility", "groundJumpAbility", "airJumpAbility");
                    break;
            }
            if (target != null)
            {
                try
                {
                    player.ActivateAbility(target);
                    Log.LogInfo("Dance breakout activated " + target.GetType().Name + " for " + action + ".");
                }
                catch (Exception ex)
                {
                    Log.LogError("Failed to activate breakout ability for " + action + ": " + ex);
                }
            }
            else
            {
                Log.LogInfo("Dance breakout: " + action + "; returning control to vanilla player input.");
            }
        }
        /// <summary>Swaps animator controller while preserving layer weights and states; pass replayStates=false if playing a state right after.</summary>
        public static void SwapAnimatorControllerSafely(Animator animator, RuntimeAnimatorController newController, bool replayStates = true)
        {
            if (animator == null || newController == null) return;
            if (animator.runtimeAnimatorController == newController) return;
            int layerCount = animator.layerCount;
            float[] layerWeights = new float[layerCount];
            AnimatorStateInfo[] stateInfos = new AnimatorStateInfo[layerCount];
            for (int i = 0; i < layerCount; i++)
            {
                layerWeights[i] = animator.GetLayerWeight(i);
                stateInfos[i] = animator.GetCurrentAnimatorStateInfo(i);
            }
            animator.runtimeAnimatorController = newController;
            animator.Rebind();
            for (int i = 0; i < layerCount && i < animator.layerCount; i++)
            {
                animator.SetLayerWeight(i, layerWeights[i]);
                if (replayStates && stateInfos[i].fullPathHash != 0)
                    animator.Play(stateInfos[i].fullPathHash, i, stateInfos[i].normalizedTime);
            }
        }
    }

    public static class BunchOfEmotesSupport
    {
        public static bool Installed { get; private set; } = false;
        private static object BoEPluginInstance = null;
        private static Type BoEPluginType = null;
        private static FieldInfo CustomAnimsField = null;
        private static bool Cached = false;
        private static Dictionary<string, int> GameAnimationByCustomAnimation =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public static void Initialize()
        {
            if (Chainloader.PluginInfos.ContainsKey("com.Dragsun.BunchOfEmotes"))
            {
                Installed = true;
                try
                {
                    BoEPluginInstance = Chainloader.PluginInfos["com.Dragsun.BunchOfEmotes"].Instance;
                    BoEPluginType = AccessTools.TypeByName("BunchOfEmotes.BunchOfEmotesPlugin");
                    if (BoEPluginType != null)
                        CustomAnimsField = BoEPluginType.GetField("myCustomAnims2", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                    BRCDanceWheelAnimsPlugin.Log.LogInfo("Bunch of Emotes integration initialized successfully.");
                }
                catch (Exception ex)
                {
                    BRCDanceWheelAnimsPlugin.Log.LogError("Failed to initialize Bunch of Emotes support: " + ex);
                }
            }
        }
        public static void CacheAnimationsIfNecessary()
        {
            if (!Installed || Cached) return;
            if (CustomAnimsField != null && BoEPluginInstance != null)
            {
                var boeDictionary = CustomAnimsField.GetValue(null) as Dictionary<int, string>;
                if (boeDictionary != null && boeDictionary.Count > 0)
                {
                    Cached = true;
                    GameAnimationByCustomAnimation.Clear();
                    foreach (var customAnim in boeDictionary)
                    {
                        if (!string.IsNullOrWhiteSpace(customAnim.Value))
                            GameAnimationByCustomAnimation[customAnim.Value.Trim()] = customAnim.Key;
                    }
                }
            }
        }
        public static bool TryGetGameAnimationForCustomAnimation(string customAnim, out int gameAnim)
        {
            gameAnim = 0;
            if (!Installed || string.IsNullOrWhiteSpace(customAnim)) return false;
            CacheAnimationsIfNecessary();
            return GameAnimationByCustomAnimation.TryGetValue(customAnim.Trim(), out gameAnim);
        }
    }

    /// <summary>
    /// Keeps custom dance poses held after DanceAbility finishes until breakout input, leaving the ground,
    /// or starting another ability, by blocking conflicting PlayAnim calls, waiting for confirm input release,
    /// and restoring mismatched animator state at the elapsed normalized time.
    /// </summary>
    public static class DanceHold
    {
        private const float ReleaseDelay = 0.2f;
        private const float ArmTimeout = 2.5f;
        private const float RestoreCooldown = 0.25f;
        private const int MaxRestores = 8;
        private static readonly FieldInfo playerField = AccessTools.Field(typeof(Ability), "p");
        private static readonly MemberInfo characterSelectSpotMember =
            BRCDanceWheelAnimsPlugin.FindInstanceMember(typeof(Reptile.Player), "inCharacterSelectSpot");
        private static readonly MemberInfo sequenceStateMember =
            BRCDanceWheelAnimsPlugin.FindInstanceMember(typeof(Reptile.Player), "sequenceState");
        private static float startTime;
        private static bool armed;
        private static int suppressFrame = -1;
        // Pose watchdog state
        private static bool abilityStopped, snapshotValid, verifyRequested;
        private static int mismatchFrames, restoreCount, blockedLogCount;
        private static float lastRestoreTime;
        private static Animator holdAnimator;
        private static RuntimeAnimatorController holdController;
        private static int holdStateHash;
        // Last sampled pose timing so restores resume at current playback position
        private static float lastNorm, lastLength, lastSpeed = 1f, lastSampleTime;
        public static Player Holder;
        public static int Hash;
        public static string ReleaseReason = "player input";
        public static bool Active { get { return Holder != null && Hash != 0; } }
        private static void ResetTracking()
        {
            armed = false; abilityStopped = false; snapshotValid = false; verifyRequested = false;
            mismatchFrames = 0; restoreCount = 0; blockedLogCount = 0; lastRestoreTime = 0f;
            holdAnimator = null; holdController = null; holdStateHash = 0;
            lastNorm = 0f; lastLength = 0f; lastSpeed = 1f; lastSampleTime = 0f;
        }
        public static void Clear()
        {
            Holder = null;
            Hash = 0;
            ResetTracking();
        }
        public static void Release(string reason)
        {
            if (Active) BRCDanceWheelAnimsPlugin.Log.LogInfo("Custom dance released (" + reason + ").");
            Clear();
        }
        // Suppress re-holding on the same frame another ability stops DanceAbility
        public static void NoteAbilityStarting(Player player)
        {
            if (!Active || player != Holder) return;
            suppressFrame = Time.frameCount;
            Release("ability started");
        }
        // Flag pose verification when a non-held PlayAnim call is blocked
        public static void NoteBlockedCall(int requestedHash)
        {
            verifyRequested = true;
            if (blockedLogCount < 3)
            {
                blockedLogCount++;
                BRCDanceWheelAnimsPlugin.Log.LogInfo("Held dance blocked a PlayAnim request (hash " + requestedHash + ").");
            }
        }
        // Begin holding from CHOSEN through DANCE/END and OnStopAbility without resetting active hold timing
        public static void TryBegin(DanceAbility dance)
        {
            if (dance == null || !BRCDanceWheelAnimsPlugin.EnableMod.Value) { Clear(); return; }
            if (suppressFrame == Time.frameCount) { Clear(); return; }
            if (dance.state != DanceAbility.State.CHOSEN && dance.state != DanceAbility.State.DANCE && dance.state != DanceAbility.State.END) { Clear(); return; }
            if (!BRCDanceWheelAnimsPlugin.IsCustomDanceAnimation(dance.danceNumber)) { Clear(); return; }
            Player player = playerField != null ? playerField.GetValue(dance) as Player : null;
            if (player == null) { Clear(); return; }
            object spot = BRCDanceWheelAnimsPlugin.ReadMember(characterSelectSpotMember, player);
            bool atCharacterSelectSpot = spot is bool spotFlag ? spotFlag :
                spot is UnityEngine.Object unitySpot ? unitySpot != null : spot != null;
            if (atCharacterSelectSpot) { Clear(); return; }
            if (!BRCDanceWheelAnimsPlugin.HasInputSources()) { Clear(); return; }
            int[] hashes = DanceAbility_Init_Patch.GetDanceHashes(dance);
            if (hashes == null || dance.danceNumber < 0 || dance.danceNumber >= hashes.Length) { Clear(); return; }
            int selectedHash = hashes[dance.danceNumber];
            if (Active && Holder == player && Hash == selectedHash)
                return;
            ResetTracking();
            Holder = player;
            Hash = selectedHash;
            startTime = Time.time;
            holdAnimator = BRCDanceWheelAnimsPlugin.FindPlayerAnimator(player);
            BRCDanceWheelAnimsPlugin.Log.LogInfo("Custom dance holding animation (slot " + dance.danceNumber + ").");
        }
        // Mark ability stopped and hold the settled dance pose
        public static void OnAbilityStopped(DanceAbility dance)
        {
            TryBegin(dance);
            if (!Active) return;
            abilityStopped = true;
            BRCDanceWheelAnimsPlugin.Log.LogInfo("Dance ability ended; pose hold active (snapshot " + (snapshotValid ? "ok" : "missing") + ").");
        }
        public static bool ShouldRelease()
        {
            if (!BRCDanceWheelAnimsPlugin.EnableMod.Value) { ReleaseReason = "mod disabled"; return true; }
            if (!Holder.IsGrounded()) { ReleaseReason = "left the ground"; return true; }
            if (Time.time - startTime < ReleaseDelay) return false;
            BRCDanceWheelAnimsPlugin.BreakoutInput action;
            bool wants = BRCDanceWheelAnimsPlugin.PlayerWantsToMove(Holder, out action);
            if (!armed)
            {
                // Wait for confirm input release or timeout so wheel selection does not immediately break out
                if (!wants) armed = true;
                else if (Time.time - startTime < ArmTimeout) return false;
            }
            if (!wants) return false;
            ReleaseReason = "player input: " + action + " via " + BRCDanceWheelAnimsPlugin.LastTrigger;
            return true;
        }
        // Per-frame tick from LateUpdate
        public static void Tick()
        {
            if (!Active) return;
            try
            {
                if (!BRCDanceWheelAnimsPlugin.EnableMod.Value) { Release("mod disabled"); return; }
                if (Time.timeScale <= 0f) return;
                object seq = BRCDanceWheelAnimsPlugin.ReadMember(sequenceStateMember, Holder);
                if (seq != null && seq.ToString() != "NONE") { Release("sequence started"); return; }
                if (ShouldRelease()) { Release(ReleaseReason); return; }
                WatchPose();
            }
            catch (Exception ex)
            {
                BRCDanceWheelAnimsPlugin.Log.LogError("Dance hold update failed, releasing: " + ex);
                Clear();
            }
        }
        private static void WatchPose()
        {
            if (holdAnimator == null) holdAnimator = BRCDanceWheelAnimsPlugin.FindPlayerAnimator(Holder);
            Animator anim = holdAnimator;
            if (anim == null || anim.layerCount == 0) return;
            if (!abilityStopped)
            {
                // Sample settled pose while DanceAbility is active
                if (!anim.IsInTransition(0))
                {
                    AnimatorStateInfo info = anim.GetCurrentAnimatorStateInfo(0);
                    if (info.fullPathHash != 0)
                    {
                        holdController = anim.runtimeAnimatorController;
                        holdStateHash = info.fullPathHash;
                        snapshotValid = true;
                        SamplePose(info);
                    }
                }
                return;
            }
            if (!snapshotValid) return;
            bool sameController = anim.runtimeAnimatorController == holdController;
            bool samePose = sameController &&
                anim.GetCurrentAnimatorStateInfo(0).fullPathHash == holdStateHash &&
                (!anim.IsInTransition(0) || anim.GetNextAnimatorStateInfo(0).fullPathHash == holdStateHash);
            if (samePose)
            {
                SamplePose(anim.GetCurrentAnimatorStateInfo(0));
                mismatchFrames = 0;
                verifyRequested = false;
                return;
            }
            mismatchFrames++;
            if (mismatchFrames < (verifyRequested ? 1 : 2)) return;
            if (Time.time - lastRestoreTime < RestoreCooldown) return;
            RestorePose(anim, sameController);
        }
        private static void SamplePose(AnimatorStateInfo info)
        {
            lastNorm = info.normalizedTime; lastLength = info.length; lastSpeed = info.speed; lastSampleTime = Time.time;
        }
        private static void RestorePose(Animator anim, bool sameController)
        {
            if (restoreCount >= MaxRestores)
            {
                Release("pose keeps being overridden by something else");
                return;
            }
            restoreCount++;
            lastRestoreTime = Time.time;
            mismatchFrames = 0;
            verifyRequested = false;
            if (!sameController)
                BRCDanceWheelAnimsPlugin.SwapAnimatorControllerSafely(anim, holdController, false);
            // Advance normalized time by elapsed game time so restore continues mid-loop
            float resume = lastNorm;
            if (lastLength > 0.0001f) resume += Mathf.Max(0f, Time.time - lastSampleTime) * lastSpeed / lastLength;
            anim.Play(holdStateHash, 0, resume);
            anim.Update(0f);
            lastNorm = resume; lastSampleTime = Time.time;
            BRCDanceWheelAnimsPlugin.Log.LogInfo("Held dance pose restored (" + (sameController ? "state" : "controller + state") +
                ", restore " + restoreCount + "/" + MaxRestores + ", resumed at " + resume.ToString("0.00") + ").");
        }
    }


    [HarmonyPatch(typeof(DanceAbility), nameof(DanceAbility.Init))]
    public static class DanceAbility_Init_Patch
    {
        private static readonly FieldInfo danceHashesField = AccessTools.Field(typeof(DanceAbility), "danceHashes");
        public static void Postfix(DanceAbility __instance)
        {
            if (!BRCDanceWheelAnimsPlugin.EnableMod.Value) return;
            ApplyDanceHashes(__instance);
        }
        internal static int[] GetDanceHashes(DanceAbility instance)
        {
            if (danceHashesField == null || instance == null) return null;
            return danceHashesField.GetValue(instance) as int[];
        }
        internal static void ApplyDanceHashes(DanceAbility instance)
        {
            int[] hashes = GetDanceHashes(instance);
            if (hashes == null || hashes.Length < 6) return;
            hashes[0] = BRCDanceWheelAnimsPlugin.ResolveAnimationHash(BRCDanceWheelAnimsPlugin.TopRockAnim.Value);
            hashes[1] = BRCDanceWheelAnimsPlugin.ResolveAnimationHash(BRCDanceWheelAnimsPlugin.PoppingAnim.Value);
            hashes[2] = BRCDanceWheelAnimsPlugin.ResolveAnimationHash(BRCDanceWheelAnimsPlugin.HouseDanceAnim.Value);
            hashes[3] = BRCDanceWheelAnimsPlugin.ResolveAnimationHash(BRCDanceWheelAnimsPlugin.BreakingAnim.Value);
            hashes[4] = BRCDanceWheelAnimsPlugin.ResolveAnimationHash(BRCDanceWheelAnimsPlugin.HiphopAnim.Value);
            hashes[5] = BRCDanceWheelAnimsPlugin.ResolveAnimationHash(BRCDanceWheelAnimsPlugin.LockingAnim.Value);
        }
    }

    [HarmonyPatch(typeof(DanceAbility), nameof(DanceAbility.OnStartAbility))]
    public static class DanceAbility_OnStartAbility_Patch
    {
        public static void Prefix(DanceAbility __instance)
        {
            DanceHold.Clear();
            if (!BRCDanceWheelAnimsPlugin.EnableMod.Value) return;
            DanceAbility_Init_Patch.ApplyDanceHashes(__instance);
        }
    }

    // Start hold on CHOSEN and clear on CANCEL
    [HarmonyPatch(typeof(DanceAbility), nameof(DanceAbility.SetState))]
    public static class DanceAbility_SetState_Hold_Patch
    {
        public static void Postfix(DanceAbility __instance, DanceAbility.State setState)
        {
            if (!BRCDanceWheelAnimsPlugin.EnableMod.Value || __instance == null)
                return;

            if (setState == DanceAbility.State.CHOSEN)
                DanceHold.TryBegin(__instance);
            else if (setState == DanceAbility.State.CANCEL)
                DanceHold.Clear();
        }
    }

    // Hold pose when DanceAbility stops normally
    [HarmonyPatch(typeof(DanceAbility), nameof(DanceAbility.OnStopAbility))]
    public static class DanceAbility_OnStopAbility_Patch
    {
        public static void Postfix(DanceAbility __instance)
        {
            DanceHold.OnAbilityStopped(__instance);
        }
    }

    // Block non-held PlayAnim calls before other prefixes (including Bunch of Emotes)
    [HarmonyPatch]
    [HarmonyPriority(Priority.First)]
    [HarmonyBefore("com.Dragsun.BunchOfEmotes")]
    public static class Player_PlayAnim_Hold_Patch
    {
        public static MethodBase TargetMethod() { return BRCDanceWheelAnimsPlugin.FindPlayerMethod("PlayAnim", typeof(int)); }
        public static bool Prepare()
        {
            bool found = TargetMethod() != null;
            if (!found && BRCDanceWheelAnimsPlugin.Log != null)
                BRCDanceWheelAnimsPlugin.Log.LogWarning("Player.PlayAnim(int, ...) not found - held dances cannot block idle requests.");
            return found;
        }
        public static bool Prefix(Reptile.Player __instance, object[] __args)
        {
            if (!DanceHold.Active || __instance != DanceHold.Holder) return true;
            int requested = (__args != null && __args.Length > 0 && __args[0] is int) ? (int)__args[0] : 0;
            if (requested == DanceHold.Hash) return true;
            if (DanceHold.ShouldRelease())
            {
                DanceHold.Release(DanceHold.ReleaseReason);
                return true;
            }
            DanceHold.NoteBlockedCall(requested);
            return false;
        }
    }

    // Release held pose when another ability starts
    [HarmonyPatch]
    public static class Player_ActivateAbility_Release_Patch
    {
        public static MethodBase TargetMethod() { return BRCDanceWheelAnimsPlugin.FindPlayerMethod("ActivateAbility", typeof(Ability)); }
        public static bool Prepare() { return TargetMethod() != null; }
        public static void Prefix(Reptile.Player __instance, object[] __args)
        {
            if (DanceHold.Active && __instance == DanceHold.Holder && __args != null && __args.Length > 0 && __args[0] != null)
                DanceHold.NoteAbilityStarting(__instance);
        }
    }
}