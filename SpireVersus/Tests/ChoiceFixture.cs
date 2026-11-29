using System;
using System.Threading.Tasks;
using SpireVersus.Combat;

public sealed class ChoiceFixture : IDuelEffects, IDuelChoiceEffects
{
    private Func<int,int,Task<int>> choose;
    private Task<int> answer;
    private TaskCompletionSource<bool> destination;
    public int Resumed { get; private set; }
    public void BindChoices(Func<int,int,DuelCard> cards, Func<int,int,int> indices, Func<int,int,Task<int>> select) => choose = select;
    public Task<bool> StartCard(int seat,DuelCard kind,int index,int target,Action<int> queue)
    {
        answer = choose(seat, 2);
        destination = new TaskCompletionSource<bool>();
        return destination.Task;
    }
    public void PumpPlay()
    {
        if (!answer.IsCompleted || destination.Task.IsCompleted) return;
        if (answer.Result != 1) throw new Exception("Wrong private choice");
        Resumed++;
        destination.SetResult(false);
    }
    public void CancelPlay() => destination?.TrySetCanceled();
    public int Block(int s) => 0;
    public void BeginTurn(int s) {}
    public void GainBlock(int s,int n) {}
    public int ResolveHit(int s,IncomingHit h) => 40;
    public int StartTurnHp(int s) => 40;
    public int Poison(int s) => 0;
    public bool IsRegent(int s) => false;
    public bool HasPotion(int s) => false;
    public int Stars(int s) => 0;
    public int Strength(int s) => 0;
    public int Cost(DuelCard c) => 1;
    public int StarCost(DuelCard c) => 0;
    public bool TargetsEnemy(DuelCard c) => false;
    public void PlayCard(int s,DuelCard c,int t,Action<int> q) => throw new Exception();
    public void UsePotion(int s) => throw new Exception();
}
 
public static class SettlementFixture
{
    public static void Verify()
    {
        var match = new DuelMatch(1,0);
        match.BeginCheckpoint(8,8,8,8,false);
        var ordered = new System.Collections.Generic.List<int>();
        for (int i = 1; i <= 3; i++)
        {
            int ordinal = i;
            match.QueueHit(0,match.Revision,4,null,() =>
            {
                ordered.Add(ordinal);
                return 8 - 4 * ordinal;
            });
        }
        match.EndTurn(0,match.Revision,0);
        if (ordered.Count != 0 || match.Active != 1) throw new Exception("Early settlement");
        match.EndTurn(1,match.Revision,hit => throw new Exception("Hit applied twice"));
        if (string.Join(",",ordered) != "1,2" || match.Winner != 0) throw new Exception("Settlement order");
    }
}
