using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The small whirls a hull leaves in the water, which roll its foam lines up. Picture only: nothing pushes on the boat, and the
/// water the boat feels does not know of them.
///
/// A hull drags the water of its wake along, so at the wake's two edges the water inside runs after the boat and the water
/// outside does not. Such an edge does not stay straight: it rolls up into a row of whirls, turning one way on the left edge
/// and the other way on the right. Each whirl here is a ring of moving water,
///   speed at distance r = S (r / R) e^{(1 − r²/R²) / 2}         (fastest, S, at r = R; nothing beyond about 3 R)
/// carried by the others, widening and slowing with age. S, R, their spread and their times are chosen by eye, from the size of the
/// curls behind the Lasers in the London 2012 medal race film; the shape is a standard shielded vortex.
/// WakeFoamMap moves the foam with them and the water shader bends the foam's pattern the same way.
/// </summary>
public class WakeEddies
{
    public struct Eddy { public Vector2 at; public float radius, speed; }   // speed + = turning from +X towards +Z
    struct Live { public Vector2 at; public float radius, speed, age; }

    /// <summary>All hulls' eddies; the foam map reads them every update.</summary>
    public static readonly List<WakeEddies> All = new List<WakeEddies>();

    const int Max = 80;
    const float Life = 11f, SlowTime = 5f;            // s
    const int Shares = 5;                             // each physics step moves one fifth of them, five steps' worth
    readonly Live[] _e = new Live[Max];
    int _n, _turn;

    public void Clear() => _n = 0;

    public void Add(Vector2 at, float radius, float speed)
    {
        int i = _n < Max ? _n++ : Oldest();
        _e[i] = new Live { at = at, radius = radius, speed = speed };
    }

    int Oldest() { int o = 0; for (int i = 1; i < _n; i++) if (_e[i].age > _e[o].age) o = i; return o; }

    public void Step(float dt)
    {
        for (int i = _n - 1; i >= 0; i--)
        {
            _e[i].age += dt;
            if (_e[i].age >= Life) _e[i] = _e[--_n];
        }
        _turn = (_turn + 1) % Shares;
        for (int i = _turn; i < _n; i += Shares)
        {
            Vector2 at = _e[i].at, v = Vector2.zero;
            for (int j = 0; j < _n; j++)
            {
                if (j == i) continue;
                float dx = at.x - _e[j].at.x, dy = at.y - _e[j].at.y, r2 = _e[j].radius * _e[j].radius * (1f + 0.12f * _e[j].age);
                float q = (dx * dx + dy * dy) / r2;
                if (q > 9f) continue;
                float s = Now(_e[j]) * Mathf.Exp(0.5f * (1f - q)) / Mathf.Sqrt(r2);
                v.x -= dy * s; v.y += dx * s;
            }
            _e[i].at = at + v * (dt * Shares);
        }
    }

    static float Now(in Live e) => e.speed * Mathf.Clamp01(e.age / 0.3f) * Mathf.Exp(-e.age / SlowTime) * Mathf.Clamp01((Life - e.age) / 3f);

    public void Collect(List<Eddy> dst)
    {
        for (int i = 0; i < _n; i++)
            dst.Add(new Eddy { at = _e[i].at, radius = _e[i].radius * Mathf.Sqrt(1f + 0.12f * _e[i].age), speed = Now(_e[i]) });
    }
}
