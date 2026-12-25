namespace Kaoline
{
    // A load replaces both objects together only after all decisions have replayed.
    internal sealed class GameSession
    {
        public StageRun Run { get; }
        public ReaderNavigation Reader { get; }

        public GameSession(StageDefinition stage)
            : this(new StageRun(stage), new ReaderNavigation(stage.letters[0])) { }

        internal GameSession(StageRun run, ReaderNavigation reader)
        {
            Run = run;
            Reader = reader;
        }
    }
}
