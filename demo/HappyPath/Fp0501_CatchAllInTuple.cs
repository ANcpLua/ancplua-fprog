namespace Demo.Fp0501_CatchAllInTuple;

[Fprog.FunctionalCore]
public static class Machine
{
    public closed record State;
    public sealed record Idle : State;
    public sealed record Running : State;
    public sealed record Done : State;

    public closed record Event;
    public sealed record Start : Event;
    public sealed record Finish : Event;

    public closed record Outcome;
    public sealed record Accepted(State State) : Outcome;
    public sealed record InvalidTransition : Outcome;

    // Each transition is named, with the outcome the catch-all gave it, so a state or event added later gets a compiler
    // warning here.
    public static Outcome Next(State state, Event input) => (state, input) switch
    {
        (Idle, Start) => new Accepted(new Running()),
        (Running, Finish) => new Accepted(new Done()),
        (Idle, Finish) => new Accepted(state),
        (Running, Start) => new Accepted(state),
        (Done, Start or Finish) => new Accepted(state),
    };
}
