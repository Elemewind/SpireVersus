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

public sealed class PileFixture : ICheckpointDeck, IDuelPileOwner, IDuelEffects
{
    private readonly System.Collections.Generic.List<DuelPile> moves = new();
    public static void Verify()
    {
        var f = new PileFixture();
        var deck = new DuelDeck(new Random(3),f,0,f);
        deck.DrawHand();
        deck.Discard(0,false);
        deck.Recycle(DuelCard.Strike,0);
        deck.DrawHand();
        if (string.Join(",",f.moves)!="Discard,Draw,Hand,Play,Discard,Draw,Hand")
            throw new Exception("Checkpoint instance movement order");
    }
    public void MoveCard(int seat,int index,DuelPile pile)
    {
        if(seat!=0 || index!=0) throw new Exception("Wrong instance");
        moves.Add(pile);
    }
    public int Count(int s)=>1;
    public DuelCard Kind(int s,int i)=>DuelCard.Strike;
    public int Upgrade(int s,int i)=>0;
    public int EnergyCost(int s,int i)=>1;
    public int StarCost(int s,int i)=>0;
    public int MaxHp(int s)=>40;
    public void PlayCheckpointCard(int s,int i,int t,Action<int> q)=>throw new Exception();
    public int Block(int s)=>0;
    public void BeginTurn(int s){}
    public void GainBlock(int s,int n){}
    public int ResolveHit(int s,IncomingHit h)=>40;
    public int StartTurnHp(int s)=>40;
    public int Poison(int s)=>0;
    public bool IsRegent(int s)=>false;
    public bool HasPotion(int s)=>false;
    public int Stars(int s)=>0;
    public int Strength(int s)=>0;
    public int Cost(DuelCard c)=>1;
    public int StarCost(DuelCard c)=>0;
    public bool TargetsEnemy(DuelCard c)=>true;
    public void PlayCard(int s,DuelCard c,int t,Action<int> q)=>throw new Exception();
    public void UsePotion(int s)=>throw new Exception();
}
