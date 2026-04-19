using BepInEx;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using MoreSlugcats;
using System;
using System.Runtime.CompilerServices;
using System.Security;
using System.Security.Permissions;

#pragma warning disable CS0618

[module: UnverifiableCode]
[assembly: SecurityPermission(SecurityAction.RequestMinimum, SkipVerification = true)]

namespace AutoNeedle;

[BepInPlugin("CaptainRedstone.AutoNeedle", "AutoNeedle", "1.0.0")]
public partial class AutoNeedle : BaseUnityPlugin
{
    public AutoNeedle() { }
    private void OnEnable()
    {
        On.RainWorld.OnModsInit += RainWorldOnOnModsInit;
    }

    private bool IsInit;
    private void RainWorldOnOnModsInit(On.RainWorld.orig_OnModsInit orig, RainWorld self)
    {
        orig(self);
        if (IsInit) return;

        try
        {
            IsInit = true;
        }
        catch (Exception ex) { Logger.LogError(ex); }

        On.Player.ctor += delegate (On.Player.orig_ctor orig, Player self, AbstractCreature abstractCreature, World world)
        {
            orig(self, abstractCreature, world);
            SetAutoNeedleGrowing(self, false);
        };

        On.Player.Update += delegate(On.Player.orig_Update orig, Player self, bool eu)
        {
            orig(self, eu);
            if (ModManager.MSC && self.SlugCatClass == MoreSlugcatsEnums.SlugcatStatsName.Spear && self.input[0].spec && !self.input[1].spec)
            {
                SetAutoNeedleGrowing(self, !GetAutoNeedleGrowing(self));
                self.room.PlaySound(GetAutoNeedleGrowing(self) ? SoundID.MENU_Checkbox_Check : SoundID.MENU_Error_Ping, pan: 0f, vol: 1.33f, pitch: 1f);
            }
        };

        try
        {
            IL.Player.GrabUpdate += delegate(ILContext il)
            {
                ILCursor cursor = new(il);
                ILLabel spearGrowHandler = cursor.DefineLabel();
                ILLabel grabHandler = cursor.DefineLabel();

                //Find "if we're decaying".
                cursor.GotoNext(MoveType.After,
                    x => x.MatchLdsfld(typeof(ModManager), nameof(ModManager.MSC)),
                    x => x.MatchBrfalse(out _),
                    x => x.MatchLdarg(0),
                    x => x.MatchCall(typeof(Player), "get_input"),
                    x => x.MatchLdcI4(0),
                    x => x.MatchLdelema(typeof(Player.InputPackage)),
                    x => x.MatchLdfld(typeof(Player.InputPackage), nameof(Player.InputPackage.pckp)));
                cursor.MoveAfterLabels();

                //Don't decay if toggled on.
                cursor.Emit(OpCodes.Ldarg_0);
                cursor.EmitDelegate(delegate (bool orig, Player self) { return orig || GetAutoNeedleGrowing(self); });

                //Find "if we're holding grab".
                cursor.GotoNext(MoveType.After,
                    x => x.MatchLdarg(0),
                    x => x.MatchCall(typeof(Player), nameof(Player.PickupPressed)),
                    x => x.MatchLdarg(0),
                    x => x.MatchCall(typeof(Player), "get_input"),
                    x => x.MatchLdcI4(0),
                    x => x.MatchLdelema(typeof(Player.InputPackage)),
                    x => x.MatchLdfld(typeof(Player.InputPackage), nameof(Player.InputPackage.pckp)));
                cursor.MoveAfterLabels();

                //Jump to regular handling if condition met, else jump to target if toggled on, else use the original escape.
                cursor.GotoNext(MoveType.Before, x => x.MatchBrfalse(out _));
                cursor.Emit(OpCodes.Brtrue, grabHandler);
                cursor.Emit(OpCodes.Ldarg_0);
                cursor.EmitDelegate(delegate(Player self) { return GetAutoNeedleGrowing(self); });
                cursor.Emit(OpCodes.Brtrue, spearGrowHandler);
                cursor.Emit(OpCodes.Ldc_I4_0);
                cursor.Index++;
                cursor.MarkLabel(grabHandler);

                //Find and mark our target.
                cursor.GotoNext(MoveType.Before,
                    x => x.MatchLdsfld(typeof(ModManager), nameof(ModManager.MSC)),
                    x => x.MatchBrfalse(out _),
                    x => x.MatchLdarg(0),
                    x => x.MatchLdfld(typeof(Player), nameof(Player.SlugCatClass)),
                    x => x.MatchLdsfld(typeof(MoreSlugcatsEnums.SlugcatStatsName), nameof(MoreSlugcatsEnums.SlugcatStatsName.Spear)),
                    x => x.MatchCall(typeof(ExtEnum<SlugcatStats.Name>).GetMethod("op_Equality")), //Thanks for the help Yuzu!
                    x => x.MatchBrfalse(out _),
                    x => x.MatchLdarg(0),
                    x => x.MatchCall(typeof(Creature), "get_grasps"),
                    x => x.MatchLdcI4(0),
                    x => x.MatchLdelemRef(),
                    x => x.MatchBrfalse(out _));
                cursor.MarkLabel(spearGrowHandler);
            };
        }
        catch (Exception ex) { Logger.LogError(ex); }
    }


    public static ConditionalWeakTable<Player, PlayerWrapper> PlayerCwt = new();
    public class PlayerWrapper
    {
        public bool autoNeedleGrowing = false;
    }
    public static void SetAutoNeedleGrowing(Player self, bool autoNeedleGrowing) { PlayerCwt.GetOrCreateValue(self).autoNeedleGrowing = autoNeedleGrowing; }
    public static bool GetAutoNeedleGrowing(Player self) { PlayerCwt.TryGetValue(self, out var results); return results.autoNeedleGrowing; }
}
