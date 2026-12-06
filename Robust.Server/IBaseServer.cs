using System;
using Robust.Shared.Log;
using Robust.Shared.Timing;

namespace Robust.Server
{
    /// <summary>
    ///     Top level class that controls the game logic of the server.
    /// </summary>
    [NotContentImplementable]
    public interface IBaseServer
    {
        /// <summary>
        ///     The maximum number of players allowed in the server.
        /// </summary>
        int MaxPlayers { get; }

        /// <summary>
        ///     The displayed name of our server.
        /// </summary>
        string ServerName { get; }

        /// <summary>
        ///     <see cref="System.Diagnostics.Stopwatch.GetTimestamp"/> when the current tick's update began.
        /// </summary>
        long TickStartTimestamp { get; }

        /// <summary>
        ///     How long the previous tick's whole update took: content, entity systems and sending game states.
        /// </summary>
        System.TimeSpan LastTickDuration { get; }

        /// <summary>
        ///     How many ticks the main loop may queue up before the simulation slows down.
        /// </summary>
        int MaxQueuedTicks { get; set; }

        /// <summary>
        ///     How much real time one loop pass may spend running queued ticks back to back before the rest is
        ///     dropped and the next tick starts late. Zero: no limit besides <see cref="MaxQueuedTicks"/>.
        /// </summary>
        System.TimeSpan CatchUpBudget { get; set; }

        /// <summary>
        ///     A tick that another queued tick follows straight away does not send game states.
        /// </summary>
        bool SkipStateSendWhileCatchingUp { get; set; }

        /// <summary>
        ///     Raised when the main loop drops queued tick time, with the time given up.
        /// </summary>
        event Action<System.TimeSpan>? TickDebtDropped;

        /// <summary>
        ///     All the time spent so far handling network input and pending tasks, which runs before the ticks of
        ///     each main loop pass.
        /// </summary>
        System.TimeSpan TotalInputTime { get; }

        /// <summary>
        ///     All the time spent so far in the per-frame update after the ticks of each main loop pass.
        /// </summary>
        System.TimeSpan TotalFrameUpdateTime { get; }

        /// <summary>
        ///     Sets up the server, loads the game, gets ready for client connections.
        /// </summary>
        /// <returns></returns>
        bool Start(ServerOptions options, Func<ILogHandler>? logHandler = null);

        /// <summary>
        ///     Hard restarts the server, shutting it down, kicking all players, and starting the server again.
        /// </summary>
        void Restart();

        /// <summary>
        ///     Shuts down the server, and ends the process.
        /// </summary>
        /// <param name="reason">Reason why the server was shut down.</param>
        void Shutdown(string? reason);

        /// <summary>
        ///     Enters the main loop of the server. This functions blocks until the server is shut down.
        /// </summary>
        void MainLoop();
    }

    internal interface IBaseServerInternal : IBaseServer
    {
        ServerOptions Options { get; }
        bool ContentStart { set; }

        void OverrideMainLoop(IGameLoop gameLoop);
        void SetCommandLineArgs(CommandLineArgs args);
    }
}
