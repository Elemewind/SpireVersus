using Godot;
using MegaCrit.Sts2.Core.Modding;

namespace ShatteredSpire;

[ModInitializer(nameof(Initialize))]
public partial class ModEntry : Node
{
    public static void Initialize()
    {
        System.Console.WriteLine("[ShatteredSpire] Milestone 1: mod initialized.");
    }
}
