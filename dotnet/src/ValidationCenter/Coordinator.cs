using System.Diagnostics;
using MahjongCodex.Replay;
using MahjongCodex.Domain.Validation;

namespace MahjongCodex.ValidationCenter;

internal sealed class Coordinator : IControl
{
    private readonly object sync = new();
    private readonly IFeed feed;
    private readonly bool retain;
    private readonly IAnalyser analyser;
    private readonly Func<IJournal> open;
    private readonly ManualResetEventSlim awake = new(true);
    private CancellationTokenSource? lifetime, frame;
    private Thread? worker;
    private bool closed, stopping, consumed;
    private readonly long expires = Environment.TickCount64 + 300000;
    private long notBefore;
    private volatile CaptureStop reason;
    private int resumeGeneration;
    private Status state;
    public event Action<Status>? Changed;
    public Status Current { get { lock (sync) return state; } }

    public Coordinator(bool offline, IFeed feed, IAnalyser analyser, Func<IJournal> open, bool retain = false)
    {
        this.retain = retain;
        this.feed = feed;
        this.analyser = analyser;
        this.open = open;
        state = new(Phase.Idle, offline, [], -1, offline ? "合成自测" : "等待查找练习桌", 0, 0, 0, 0, 0, null, [], []);
    }

    // UI subscribers post updates to their dispatcher, never wait on the worker.
    private void Publish(Status next)
    {
        state = next;
        if (!closed) Changed?.Invoke(next);
    }

    private void Clear(Phase phase, string message) =>
        Publish(state with { Phase = phase, Message = message, Fps = 0, PreviewPng = null, Readings = [] });

    public void Execute(ActionId action, int selected = 0)
    {
        lock (sync)
        {
            if (closed || stopping) return;
            if (action is ActionId.Stop or ActionId.Emergency)
            {
                if (!state.Offline)
                {
                    consumed = true;
                    state = state with { Choices = [], Selected = -1 };
                }
                reason = action == ActionId.Emergency ? CaptureStop.Emergency : CaptureStop.Manual;
                stopping = lifetime != null;
                lifetime?.Cancel();
                awake.Set();
                Clear(Phase.Stopped, action == ActionId.Stop ? "已停止取帧" : "紧急停止");
                return;
            }
            if (lifetime != null)
            {
                if (action == ActionId.Pause && state.Phase is Phase.Running or Phase.Waiting)
                {
                    awake.Reset();
                    frame?.Cancel();
                    Clear(Phase.Paused, "已暂停取帧");
                }
                else if (action == ActionId.Resume && state.Phase == Phase.Paused)
                {
                    resumeGeneration++;
                    Arm();
                    awake.Set();
                }
                return;
            }
            if (!state.Offline && (consumed || Environment.TickCount64 > expires))
            {
                state = state with { Choices = [], Selected = -1 };
                Clear(Phase.Stopped, "本次授权已结束，请重新确认就绪");
                return;
            }
            if (action == ActionId.Detect)
            {
                Target[] candidates;
                try { candidates = feed.Find(); }
                catch { candidates = []; }
                state = state with { Choices = candidates, Selected = candidates.Length == 1 ? 0 : -1 };
                Clear(candidates.Length == 0 ? Phase.Idle : Phase.Ready, candidates.Length switch
                {
                    0 => "未找到符合条件的窗口", 1 => "等待开始", _ => "请先选择目标窗口"
                });
            }
            else if (action == ActionId.Start && (uint)selected < state.Choices.Length)
            {
                Target target = state.Choices[selected];
                reason = CaptureStop.TimeLimit;
                consumed = !state.Offline;
                if (feed is DemoFeed demo) demo.Reset();
                if (analyser is HandLocator cold) cold.Reset();
                lifetime = new();
                var token = lifetime.Token;
                awake.Set();
                state = state with { Frames = 0, Selected = selected, Keys = 0, Faults = 0, Events = [], LatencyMs = 0 };
                worker = new Thread(() => Loop(target, token)) { IsBackground = true, Name = "Validation" };
                worker.SetApartmentState(ApartmentState.STA);
                Arm();
                worker.Start();
            }
        }
    }

    private void Arm()
    {
        notBefore = Environment.TickCount64 + (state.Offline ? 0 : 4000);
        Clear(Phase.Waiting, state.Offline ? "等待牌桌" : "请切回游戏，4 秒后核验");
    }

    private Target? Refresh(Target target)
    {
        var same = feed.Find().Where(t => t.Handle == target.Handle && t.Pid == target.Pid &&
            t.Revision == target.Revision).ToArray();
        return same.Length == 1 ? same[0] : null;
    }

    internal static bool PauseRequired(long missingMs) => missingMs >= 120000;

    private void Loop(Target target, CancellationToken token)
    {
        var timer = Stopwatch.StartNew();
        bool failed = false, completed = false, gap = false;
        var locator = analyser as HandLocator;
        var tiles = retain && locator != null ? new TileSamples() : null;
        CalibrationTrace? trace = null;
        IJournal? journal = null;
        long boostUntil = 0;
        int generation = resumeGeneration;
        long seq = 0, previous = -1, lastDisplay = 0;
        int misses = 0;
        long lostAt = -1;
        try
        {
            journal = open();
            if (locator != null && journal is ValidationJournal log) trace = log.BeginCalibration();
            while (!token.IsCancellationRequested && (analyser is not HandLocator || timer.Elapsed < TimeSpan.FromMinutes(30)))
            {
                if (!awake.Wait(200)) continue;
                if (Environment.TickCount64 < Interlocked.Read(ref notBefore))
                {
                    token.WaitHandle.WaitOne(100);
                    continue;
                }
                using var operation = CancellationTokenSource.CreateLinkedTokenSource(token);
                lock (sync)
                {
                    if (!awake.IsSet || stopping || token.IsCancellationRequested || Environment.TickCount64 < notBefore) continue;
                    if (generation != resumeGeneration)
                    {
                        generation = resumeGeneration;
                        misses = 0;
                        lostAt = -1;
                        lastDisplay = 0;
                        locator?.Reset();
                        tiles?.ClearPending();
                    }
                    frame = operation;
                }
                int interval = 200;
                long started = timer.ElapsedMilliseconds;
                var outcome = CaptureOutcome.Cancelled;
                long? recorded = null;
                int candidates = 0;
                void RecordGap(string code)
                {
                    if (seq == 0 || gap) return;
                    previous = Math.Max(previous + 1, started);
                    var changes = journal.Append(new Sample(++seq, previous, target.Width, target.Height, target.Dpi,
                        (int)(timer.ElapsedMilliseconds - started), new(false, false, [], [code])), null);
                    recorded = seq;
                    gap = true;
                    lock (sync)
                        state = state with { Frames = seq, Faults = journal.Faults,
                            Events = changes.Concat(state.Events).Take(48).ToArray() };
                }
                try
                {
                    var ct = operation.Token;
                    Pixels? pixels = feed.Grab(target, ct);
                    if (pixels == null)
                    {
                        ct.ThrowIfCancellationRequested();
                        var updated = Refresh(target);
                        lock (sync)
                        {
                            ct.ThrowIfCancellationRequested();
                            locator?.Reset();
                            tiles?.ClearPending();
                            outcome = updated == null ? CaptureOutcome.WindowUnavailable : CaptureOutcome.FrameRejected;
                            if (trace != null) RecordGap("signal_lost");
                            if (++misses >= 10 || state.Offline && updated == null)
                            {
                                awake.Reset();
                                Clear(Phase.Paused, "目标不可用，恢复前请核对窗口或停止后重新查找");
                            }
                            else
                            {
                                target = updated ?? target;
                                var choices = (Target[])state.Choices.Clone();
                                choices[state.Selected] = target;
                                state = state with { Choices = choices };
                                Clear(Phase.Waiting, updated == null ? "目标不可见，等待原窗口" : "窗口变化，重新校准");
                            }
                        }
                        token.WaitHandle.WaitOne(500);
                        continue;
                    }
                    misses = 0;
                    Observation o;
                    byte[][] masks = [];
                    try
                    {
                        ct.ThrowIfCancellationRequested();
                        if (pixels.Width != target.Width || pixels.Height != target.Height ||
                            pixels.Bgr.LongLength != (long)target.Width * target.Height * 3)
                            throw new InvalidOperationException();
                        o = analyser.Inspect(pixels, ct);
                        candidates = locator?.Candidates ?? 0;
                        if (tiles != null) masks = tiles.Collect(pixels, locator!.Row);
                    }
                    finally { Array.Clear(pixels.Bgr); }
                    ct.ThrowIfCancellationRequested();
                    if (!o.Table && !o.End)
                    {
                        outcome = o.Issues.Contains("unstable") ? CaptureOutcome.Unstable : CaptureOutcome.Missing;
                        if (lostAt < 0) lostAt = started;
                        RecordGap("signal_lost");
                        long elapsed = started - lostAt;
                        lock (sync)
                        {
                            ct.ThrowIfCancellationRequested();
                            if (locator != null && PauseRequired(elapsed))
                            {
                                awake.Reset();
                                Clear(Phase.Paused, "两分钟未定位，已暂停，可恢复");
                            }
                            else Clear(Phase.Waiting, seq == 0 ? "等待可定位的牌桌" :
                                elapsed >= 30000 ? "暂未定位，低频等待恢复" : "暂未定位，等待重同步");
                        }
                        token.WaitHandle.WaitOne(elapsed >= 30000 ? 1000 : 250);
                        continue;
                    }
                    lostAt = -1;
                    gap = false;
                    var stamp = Math.Max(previous + 1, started);
                    var png = SafeView.Render(o, target.Width, target.Height, (analyser as HandLocator)?.Row);
                    ct.ThrowIfCancellationRequested();
                    var sample = new Sample(seq + 1, stamp, target.Width, target.Height, target.Dpi,
                        (int)(timer.ElapsedMilliseconds - started), o);
                    var events = journal.Append(sample, png);
                    outcome = CaptureOutcome.Located;
                    recorded = ++seq;
                    previous = stamp;
                    if (journal is ValidationJournal archive && masks.Length > 0)
                        foreach (var mask in masks)
                        {
                            ct.ThrowIfCancellationRequested();
                            archive.AddTileMask(mask);
                        }
                    if (events.Length > 0) boostUntil = started + 750;
                    interval = locator != null ? (started < boostUntil ? 100 : 200) :
                        events.Length != 0 || o.Issues.Length > 0 ? 100 : 200;
                    lock (sync)
                    {
                        if (!ct.IsCancellationRequested)
                        {
                            double fps = lastDisplay == 0 ? 0 : 1000d / Math.Max(1, started - lastDisplay);
                            lastDisplay = started;
                            Publish(state with { Phase = Phase.Running, Message = o.End ? "对局结束" :
                                locator != null ? $"未校准 {1 + (trace?.Located ?? 0)} · 中断 {trace?.Gaps ?? 0}" :
                                o.Issues.Length == 0 ? "牌桌识别中" : "存在待核验区域",
                                Frames = seq, Keys = journal.Keys, Faults = journal.Faults, Fps = fps,
                                LatencyMs = sample.LatencyMs, PreviewPng = png, Readings = o.Readings,
                                Events = events.Concat(o.Issues.Where(x => x != "uncalibrated")).Select(e => $"第 {seq} 帧　{e}")
                                    .Concat(state.Events).Take(48).ToArray() });
                        }
                    }
                    if (o.End) { completed = true; break; }
                }
                catch (OperationCanceledException) when (operation.IsCancellationRequested) { }
                catch { outcome = CaptureOutcome.Error; throw; }
                finally
                {
                    lock (sync) frame = null;
                    trace?.Record(started, outcome, candidates, recorded);
                }
                token.WaitHandle.WaitOne(Math.Max(0, interval - (int)(timer.ElapsedMilliseconds - started)));
            }

        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception) { failed = true; }
        finally
        {
            if (trace != null) trace.Stop = failed ? CaptureStop.Fault : completed ? CaptureStop.Completed : reason;
            try { journal?.Dispose(); }
            catch { failed = true; }
            lock (sync)
            {
                stopping = false;
                lifetime?.Dispose();
                lifetime = null;
                state = state with { Choices = [], Selected = -1 };
                Clear(failed ? Phase.Fault : Phase.Stopped, failed ? "验证中断，请检查环境和记录目录" :
                    completed ? "对局结束，报告已生成" : reason == CaptureStop.TimeLimit ? "已达本次授权时限" :
                    reason == CaptureStop.Emergency ? "已紧急停止" : "采集已停止");
            }
        }
    }

    public void Dispose()
    {
        Thread? join;
        lock (sync)
        {
            if (closed) return;
            if (lifetime != null && !stopping) reason = CaptureStop.Closed;
            closed = true;
            lifetime?.Cancel();
            awake.Set();
            join = worker;
        }
        if (join != Thread.CurrentThread && (join == null || join.Join(3000))) awake.Dispose();
    }
}
