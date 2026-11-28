using UnityEngine;
using System.Reflection;
using System.Text;

public static class BalanceSim
{
    // Tests the given map rows. For each, every team mix of size[i] at upgrade level lvl[i] fights every
    // possible skirmish, the castle (from row 3) and, for the last entry, the King.
    public static string Run(object[][] enemies, object[][] rules, int[] rows, int[] size, int[] lvl)
    {
        if (!Application.isPlaying) return "not playing";
        var comp = GameObject.Find("KeyboardArmyPrototype").GetComponent("KeyboardArmyPrototype");
        var t = comp.GetType();
        foreach (var e in enemies) t.GetMethod("DebugSetEnemy").Invoke(comp, new object[] { e[0], System.Convert.ToSingle(e[1]), System.Convert.ToSingle(e[2]), System.Convert.ToSingle(e[3]) });
        foreach (var r in rules) t.GetMethod("DebugSetRule").Invoke(comp, new object[] { r[0], System.Convert.ToSingle(r[1]) });
        var m = t.GetMethod("DebugFight");
        var tbl = (System.Array)t.GetField("SkirmishByRow", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        var tier = t.GetMethod("Tier", BindingFlags.Static | BindingFlags.NonPublic);
        var sb = new StringBuilder();
        for (int i = 0; i < rows.Length; i++)
        {
            int r = rows[i];
            int nopt = ((System.Array)tbl.GetValue((int)tier.Invoke(null, new object[] { r }))).Length;
            for (int o = (i == rows.Length - 1 ? -2 : -1); o < nopt; o++)
            {
                if (o == -1 && r < 3) continue;
                int k = size[i], wins = 0, total = 0, bestLoss = 99, minT = 999, maxT = 0; string best = "-";
                for (int a = 0; a <= k; a++) for (int b = 0; a + b <= k; b++)
                {
                    int c = k - a - b; total++;
                    string res = (string)m.Invoke(comp, new object[] { r, o, a, b, c, lvl[i] });
                    if (res[0] != 'W') continue;
                    int secs = int.Parse(res.Substring(res.IndexOf('/') + 1).TrimEnd('s'));
                    if (secs < minT) minT = secs; if (secs > maxT) maxT = secs;
                    wins++;
                    int loss = int.Parse(res.Substring(1, res.IndexOf('/') - 1));
                    if (loss < bestLoss) { bestLoss = loss; best = a + "/" + b + "/" + c + " " + res; }
                }
                sb.Append("r" + r + (o == -2 ? " KING" : o == -1 ? " cas" : " o" + o) + " k" + k + "L" + lvl[i] + ": win " + wins + "/" + total + " best " + best + " time " + minT + "-" + maxT + "s\n");
            }
        }
        t.GetMethod("NewRun", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(comp, null);
        return sb.ToString();
    }
}
