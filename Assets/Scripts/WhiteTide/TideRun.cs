using System;
using System.Collections.Generic;

namespace CardGame.WhiteTide
{
    /// <summary>白潮留名的一次渡河。只在本场景中生效，不访问正式 Run、存档或随机数。</summary>
    public sealed class TideRun
    {
        public const int Lamps = 3, Cards = 4, Waves = 3;
        public const int Falcon = 3, Fare = 2;
        public static readonly string[] Beasts = { "松鼠斥候", "石甲龟", "野狼", "疾风隼" };
        public static readonly string[] Names = { "阿禾", "裴川", "许婆婆" };
        public static readonly int[] Fire = { 2, 4, 3, 1 };

        // 每个阵列是连续三潮的左、中、右潮力。先用普通牌教学，再要求合守或调度余温。
        private static readonly int[][] Routes =
        {
            new[] { 3,4,5,  6,4,5,  5,7,4 },
            new[] { 4,4,4,  5,5,5,  4,7,5 },
            new[] { 3,5,4,  5,4,6,  6,5,5 },
            new[] { 5,3,4,  4,6,4,  5,5,6 }
        };

        public enum Promise { Unknown, Wick, Reserve }
        public enum Placement { Valid, Closed, Full, OldPair, AlreadyFused }
        public static int RouteCount => Routes.Length;
        public int Route { get; }
        public int Wave { get; private set; }
        public int Revision { get; private set; }
        public int Warmth { get; private set; } = 2;
        public int Met { get; private set; }
        public int Remaining { get; private set; } = Lamps;
        public int Priority { get; private set; } = -1;
        public int Reserved { get; private set; }
        public int AtRisk { get; private set; }
        public int UsedPairs { get; private set; }
        public int PairsMade { get; private set; }
        public bool Finished => Wave == Waves || Remaining == 0;
        public bool CanRescue => Finished && Remaining == Lamps && Warmth >= Fare && !Ferryman;
        public bool Ferryman { get; private set; }
        public bool CanUndo => _history.Count != 0;
        public bool HasFormation => _positions != 0 || Priority >= 0;
        public bool Ready => Met == Lamps && !Finished;
        public int Placed { get; private set; }
        public int Pair { get; private set; }

        private readonly Promise[] _promises = new Promise[Lamps];
        private readonly int[] _power = new int[Lamps], _topUp = new int[Lamps], _occupants = new int[Lamps];
        private readonly Stack<(int positions, int priority)> _history = new();
        private int _lost, _positions;

        public TideRun(int route = 0)
        {
            if (route < 0 || route >= RouteCount) throw new ArgumentOutOfRangeException(nameof(route));
            Route = route;
            Calculate();
        }

        public Promise Choice(int lamp) => _promises[lamp];
        public bool Lost(int lamp) => (_lost & (1 << lamp)) != 0;
        public int Demand(int lamp, int ahead = 0) => DemandAt(Wave + ahead, lamp);
        internal int DemandAt(int wave, int lamp) => wave < 0 || wave >= Waves ? 0 : Routes[Route][wave * Lamps + lamp];
        public int Power(int lamp) => _power[lamp];
        public int TopUp(int lamp) => _topUp[lamp];
        public int Deficit(int lamp) => Math.Max(0, Demand(lamp) - _power[lamp]);
        public bool Failing(int lamp) => !Lost(lamp) && Deficit(lamp) > _topUp[lamp];
        public int Occupants(int lamp) => _occupants[lamp];
        public int Station(int card) => ((_positions >> (card * 2)) & 3) - 1;
        public bool PairUsed(int pair) => (UsedPairs & (1 << pair)) != 0;
        public static bool IsPair(int mask) => (mask & (mask - 1)) != 0;

        public bool Meet(int lamp, Promise promise)
        {
            if (lamp < 0 || lamp >= Lamps || promise == Promise.Unknown || _promises[lamp] != Promise.Unknown || Finished) return false;
            _promises[lamp] = promise;
            if (promise == Promise.Reserve) Warmth += 2;
            Met++;
            Calculate();
            return true;
        }

        public Placement CanSend(int card, int lamp)
        {
            if (!Ready || card < 0 || card >= Cards || lamp < -1 || lamp >= Lamps ||
                (lamp >= 0 && Lost(lamp))) return Placement.Closed;
            if (lamp < 0 || Station(card) == lamp || _occupants[lamp] == 0) return Placement.Valid;
            if (IsPair(_occupants[lamp])) return Placement.Full;
            if (Pair != 0 && (Pair & (1 << card)) == 0) return Placement.AlreadyFused;
            return PairUsed(_occupants[lamp] | (1 << card)) ? Placement.OldPair : Placement.Valid;
        }

        // 两位记录一张牌的去处，0 留手。撤销和重排不用复制整局。
        public bool Send(int card, int lamp)
        {
            if (CanSend(card, lamp) != Placement.Valid || Station(card) == lamp) return false;
            _history.Push((_positions, Priority));
            int shift = card * 2;
            _positions = (_positions & ~(3 << shift)) | ((lamp + 1) << shift);
            Calculate();
            return true;
        }

        // A separate scratch board handles hover. It cannot consume warmth or change the undo stack.
        public bool Preview(TideRun source, int card, int lamp)
        {
            if (source == this || Route != source.Route || source.CanSend(card, lamp) != Placement.Valid ||
                source.Station(card) == lamp) return false;
            _history.Clear();
            Ferryman = false;
            Array.Copy(source._promises, _promises, Lamps);
            _lost = source._lost;
            Wave = source.Wave;
            Priority = source.Priority;
            Met = source.Met;
            Warmth = source.Warmth;
            Remaining = source.Remaining;
            UsedPairs = source.UsedPairs;
            PairsMade = source.PairsMade;
            int shift = card * 2;
            _positions = (source._positions & ~(3 << shift)) | ((lamp + 1) << shift);
            Calculate();
            return true;
        }

        public void Prioritize(int lamp)
        {
            if (!Ready || lamp < 0 || lamp >= Lamps || Lost(lamp)) return;
            _history.Push((_positions, Priority));
            Priority = Priority == lamp ? -1 : lamp;
            Calculate();
        }

        public void Undo()
        {
            if (!CanUndo) return;
            (_positions, Priority) = _history.Pop();
            Calculate();
        }

        public void Clear()
        {
            if (!HasFormation) return;
            _history.Push((_positions, Priority));
            _positions = 0;
            Priority = -1;
            Calculate();
        }

        private void Calculate()
        {
            Revision++;
            Reserved = AtRisk = Placed = Pair = 0;
            for (int i = 0; i < Lamps; i++)
            {
                _power[i] = _promises[i] == Promise.Wick ? 1 : 0;
                _topUp[i] = _occupants[i] = 0;
            }
            for (int i = 0; i < Cards; i++)
            {
                int slot = Station(i);
                if (slot < 0) continue;
                Placed++;
                _power[slot] += Fire[i];
                _occupants[slot] |= 1 << i;
                if (i != Falcon) continue;
                if (slot > 0) _power[slot - 1]++;
                if (slot + 1 < Lamps) _power[slot + 1]++;
            }
            for (int i = 0; i < Lamps; i++)
            {
                if (!IsPair(_occupants[i])) continue;
                Pair = _occupants[i];
                _power[i]++;
            }
            if (!Ready) return;
            // 先保指定的灯，其余按缺口从小到大。补不满时不浪费余温。
            if (Priority >= 0) Reserve(Priority);
            for (int pass = 0; pass < Lamps; pass++)
            {
                int next = -1;
                for (int i = 0; i < Lamps; i++)
                {
                    if (Lost(i) || _topUp[i] > 0 || Deficit(i) < 1 || i == Priority) continue;
                    if (next < 0 || Deficit(i) < Deficit(next)) next = i;
                }
                if (next < 0 || !Reserve(next)) break;
            }
            for (int i = 0; i < Lamps; i++) if (Failing(i)) AtRisk++;
        }

        private bool Reserve(int lamp)
        {
            int need = Deficit(lamp);
            if (need > Warmth - Reserved) return false;
            _topUp[lamp] = need;
            Reserved += need;
            return true;
        }

        public readonly struct Result
        {
            public readonly int LostMask, Spent, PairMask, WaveIndex;
            public Result(int lost, int cost, int pair, int wave)
            {
                LostMask = lost;
                Spent = cost;
                PairMask = pair;
                WaveIndex = wave;
            }
        }

        public Result Ring()
        {
            if (!Ready) throw new InvalidOperationException("当前无法迎潮。");
            int lost = 0;
            for (int i = 0; i < Lamps; i++)
                if (Failing(i)) lost |= 1 << i;

            var result = new Result(lost, Reserved, Pair, Wave);
            Warmth -= Reserved;
            if (Pair != 0)
            {
                UsedPairs |= 1 << Pair;
                PairsMade++;
            }
            _lost |= lost;
            Remaining -= AtRisk;
            Wave++;
            _positions = 0;
            Priority = -1;
            _history.Clear();
            Calculate();
            return result;
        }

        public bool BringFerryman()
        {
            if (!CanRescue) return false;
            Warmth -= Fare;
            Ferryman = true;
            Revision++;
            return true;
        }
    }
}
