// Stronghold.Sim / Render/FxLocks.cs
//
// 逐行移植自 public/js/render/fx/locks.js：锁定准星（蕾缪安）——跟随被锁单位、最后位置保留、
// LOCK_T / LOCK_FADE 计时、开火/炮弹落地释放、撤退或阵亡立即消失、held lock 等技能结束，
// 以及最多 48 个、最近的锁选择。不搬 PIXI 精灵（输出位置/旋转/缩放/透明度）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    /// <summary>一个锁定准星（locks.js 的 L）。</summary>
    public sealed class LockRec
    {
        public FxView view;
        public int? id;
        public int? src;
        public double x, y, z, t, idle, max, outT, sx, sy;
        public bool shell, hold;
        // 输出
        public double ringX, ringY, ringRot, ringScale, ringA;
        public double coreX, coreY, coreScale, coreA;
    }

    public sealed class FxLocks
    {
        /// <summary>射击者最后一次锁/炮弹/轰击之后，锁还能活多久（game s），淡出（实时秒），同时最多几个。</summary>
        public const double LOCK_T = 5, LOCK_FADE = 0.2;
        public const int MAX_LOCKS = 48;

        /// <summary>UF.SKILL（shared/constants.js）。</summary>
        public const int UF_SKILL = 16;

        readonly List<LockRec> _free = new List<LockRec>();
        public readonly List<LockRec> Locks = new List<LockRec>();
        /// <summary>池里可复用的记录数（冒烟 / 对拍用）。</summary>
        public int FreeCount => _free.Count;

        /// <summary>
        /// fx 'lock'：被锁敌人身上的准星（跟随后者；目标消失后留在最后位置），
        /// 直到炮弹落地或同一射击者的 'crit' 开火；射击者最后一次动作后 LOCK_T（game s）结束。
        /// </summary>
        public LockRec Lock(FxView view, int? src, double x, double y, double z, bool hold, double timeScale)
        {
            var L = _free.Count > 0 ? _free[_free.Count - 1] : null;
            if (L != null) _free.RemoveAt(_free.Count - 1);
            else L = new LockRec();
            L.view = view;
            L.id = view != null ? view.id : (int?)null;
            L.src = src;
            L.x = x; L.y = y; L.z = z;
            L.t = 0; L.idle = 0; L.max = LOCK_T / FxProjectiles.Ts(timeScale);
            L.outT = -1; L.shell = false; L.sx = x; L.sy = y; L.hold = hold;
            L.ringA = 0; L.coreA = 0;
            Locks.Add(L);
            if (Locks.Count > MAX_LOCKS)
            {
                var o = Locks[0];
                Locks.RemoveAt(0);
                FreeLock(o);
            }
            return L;
        }

        /// <summary>射击者又有动作（新锁 / 炮弹 / 轰击）：它的活锁重新计时。</summary>
        public void TouchLocks(int? src)
        {
            if (src == null) return;
            foreach (var L in Locks) if (L.src == src) L.idle = 0;
        }

        /// <summary>射击者 src 最近的活锁（within 格内；free 只要还没被炮弹接管的）。</summary>
        public LockRec NearestLock(int? src, double x, double y, double within, bool free)
        {
            LockRec best = null;
            double bd = double.PositiveInfinity;
            foreach (var L in Locks)
            {
                if (L.outT >= 0 || (free && L.shell)) continue;
                if (src != null && L.src != null && L.src != src) continue;
                double d = FxMath.Hypot(L.x - x, L.y - y);
                if (d < bd - 1e-9) { bd = d; best = L; }
            }
            return best != null && bd <= within ? best : null;
        }

        /// <summary>淡出（同时向外弹开）。</summary>
        public static void ReleaseLock(LockRec L) { if (L != null && L.outT < 0) L.outT = 0; }

        void FreeLock(LockRec L)
        {
            L.view = null;
            _free.Add(L);
        }

        /// <summary>
        /// 推进准星：计时、结束判定（射击者阵亡/撤退立即消失；held lock 在技能运行期间不计时）、
        /// 跟随目标、位置/旋转/缩放/透明度。
        /// </summary>
        public void UpdateLocks(double dt, ProjCamera cam, Func<int, FxView> viewOf, bool hasViewLookup)
        {
            if (Locks.Count == 0) return;
            for (int i = Locks.Count - 1; i >= 0; i--)
            {
                var L = Locks[i];
                L.t += dt;
                L.idle += dt;
                if (L.outT < 0 && L.idle >= L.max) L.outT = 0;
                if (L.outT < 0 && !L.shell && L.src != null && hasViewLookup)
                {
                    var sv = viewOf != null ? viewOf(L.src.Value) : null;
                    if (sv == null || sv.alive == false) L.outT = 0;
                    else if (L.hold && (sv.flags & UF_SKILL) != 0) L.idle = 0;
                }
                if (L.outT >= 0)
                {
                    L.outT += dt;
                    if (L.outT >= LOCK_FADE) { Locks.RemoveAt(i); FreeLock(L); continue; }
                }
                var v = L.view;
                if (v != null && !v.destroyed && v.alive != false)
                {
                    L.x = v.x; L.y = v.y;
                    L.z = FxCamera.BodyZ(cam, v, FxCamera.SHOT_HEIGHT["aim"]);
                }
                var p = cam.Project(L.x, L.y, L.z, new ProjPoint());
                double s = p.s;
                double outv = L.outT >= 0 ? L.outT / LOCK_FADE : 0;
                double pop = L.t < 0.16 ? 1.7 - 0.7 * FxLimits.EaseOut(L.t / 0.16) : 1 + 0.05 * DetMath.Sin(L.t * 9);
                double a = L.outT >= 0 ? 1 - outv : Math.Min(1, L.t / 0.06);
                L.ringX = p.x; L.ringY = p.y;
                L.ringRot = L.t * 1.8;
                L.ringScale = (s * 0.95 * pop * (1 + outv * 0.6)) / 128;
                L.ringA = 0.95 * a;
                L.coreX = p.x; L.coreY = p.y;
                L.coreScale = ((s * 0.4) / 128) * (1 + 0.25 * DetMath.Sin(L.t * 14));
                L.coreA = 0.7 * a;
            }
        }
    }
}
