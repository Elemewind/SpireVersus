using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;

namespace ShatteredSpire;

[ModInitializer(nameof(Initialize))]
public partial class ModEntry : Node
{
    public static void Initialize()
    {
        new Harmony("ShatteredSpire.MapProbe").PatchAll(typeof(ModEntry).Assembly);
        System.Console.WriteLine("[ShatteredSpire] Map probe loaded; use shardfields_probe in a non-saving single-player test run.");
    }
}
