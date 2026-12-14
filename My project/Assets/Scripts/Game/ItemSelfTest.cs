using System.Collections;
using System.Text;
using UnityEngine;

namespace Heist
{
    /// Play-mode check of every item and the gift rules against a stationary enemy. Add to a map scene together with
    /// DebugMatch (bots off, 2 teams x 2), press Play; results go to the console and ArtSource/out/item-selftest.txt.
    public class ItemSelfTest : MonoBehaviour
    {
        readonly StringBuilder _log = new();
        int _pass, _fail;
        PlayerController A, A2, B, B2;
        MatchManager mm;

        IEnumerator Start()
        {
            while ((mm = MatchManager.Instance) == null || mm.phase != "playing") yield return null;
            A = mm.Find("t1-1"); A2 = mm.Find("t1-2"); B = mm.Find("t2-1"); B2 = mm.Find("t2-2");
            foreach (var b in FindObjectsByType<Bot>(FindObjectsSortMode.None)) b.enabled = false;
            var spawner = FindFirstObjectByType<ItemSpawner>(); if (spawner != null) spawner.Stop();

            yield return Case("snowball stuns the carrier and makes them drop the gift", Snowball());
            yield return Case("coal reverses controls", Coal());
            yield return Case("candy cane pulls the carrier in and steals the gift", CandyCane());
            yield return Case("tinsel shield blocks a snowball and breaks", Shield());
            yield return Case("tinsel shield blocks a touch steal", ShieldSteal());
            yield return Case("eggnog speeds up the user", Eggnog());
            yield return Case("reindeer bell speeds up the whole team", Bell());
            yield return Case("ice patch puts enemies on ice", IcePatch());
            yield return Case("mistletoe trap freezes the carrier and drops the gift", Mistletoe());
            yield return Case("santa sack makes the carrier unstealable", Sack());
            yield return Case("santa sack is refused when not carrying", SackNotCarrier());
            yield return Case("pass throws the gift and it lands neutral", Pass());
            yield return Case("touch steal moves the gift with stun and grace", TouchSteal());

            _log.Insert(0, $"Item self-test: {_pass} passed, {_fail} failed\n");
            Debug.Log(_log.ToString());
            try { System.IO.File.WriteAllText(System.IO.Path.Combine(Application.dataPath, "..", "ArtSource", "out", "item-selftest.txt"), _log.ToString()); } catch { }
        }

        IEnumerator Case(string name, IEnumerator body)
        {
            _current = true; _why = "";
            yield return Reset();
            yield return body;
            if (_current) _pass++; else _fail++;
            _log.AppendLine((_current ? "PASS " : "FAIL ") + name + (_current ? "" : "  -- " + _why));
        }
        bool _current; string _why;
        void Expect(bool ok, string what) { if (!ok && _current) { _current = false; _why = what; } }

        // ------------------------------------------------------------------ helpers
        IEnumerator Reset()
        {
            foreach (var p in mm.players)
            {
                p.SetMove(Vector2.zero);
                var st = p.GetComponent<PlayerStatus>();
                foreach (StatusKind k in System.Enum.GetValues(typeof(StatusKind))) st.Remove(k);
                p.GetComponent<PlayerInventory>().itemId = null;
            }
            foreach (var a in FindObjectsByType<AreaEffect>(FindObjectsSortMode.None)) Destroy(a.gameObject);
            foreach (var pr in FindObjectsByType<Projectile>(FindObjectsSortMode.None)) Destroy(pr.gameObject);
            Place(A2, new Vector2(8, 28)); Place(B2, new Vector2(52, 28));
            Place(A, new Vector2(16, 18)); Place(B, new Vector2(20, 18));
            mm.gift.SetCarrier(B);
            yield return Face(A, Vector2.right);
            Place(A, new Vector2(16, 18)); Place(B, new Vector2(20, 18));
            B.GetComponent<PlayerStatus>().Remove(StatusKind.grace);
            yield return new WaitForFixedUpdate();
        }

        static void Place(PlayerController p, Vector2 pos)
        {
            var rb = p.GetComponent<Rigidbody2D>(); rb.position = pos; rb.linearVelocity = Vector2.zero; p.transform.position = pos;
        }

        static IEnumerator Face(PlayerController p, Vector2 dir) { p.SetMove(dir); yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate(); p.SetMove(Vector2.zero); }

        bool Use(PlayerController p, string item) { var inv = p.GetComponent<PlayerInventory>(); inv.itemId = null; inv.Give(item); return inv.Use(); }
        bool Has(PlayerController p, StatusKind k) => p.GetComponent<PlayerStatus>().Has(k);

        // ------------------------------------------------------------------ cases
        IEnumerator Snowball()
        {
            Expect(Use(A, "snowball"), "Use() returned false");
            yield return new WaitForSeconds(0.6f);
            Expect(Has(B, StatusKind.stunned), "target not stunned");
            Expect(mm.Carrier != B, "carrier kept the gift");
        }

        IEnumerator Coal()
        {
            Expect(Use(A, "coal"), "Use() returned false");
            yield return new WaitForSeconds(0.6f);
            Expect(Has(B, StatusKind.reversed), "target not reversed");
        }

        IEnumerator CandyCane()
        {
            Expect(Use(A, "candy_cane"), "Use() returned false");
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
            Expect(Vector2.Distance(A.transform.position, B.transform.position) < 2.5f, "target not pulled");
            Expect(mm.Carrier == A, "gift not stolen by the hooker (carrier=" + (mm.Carrier ? mm.Carrier.playerName : "none") + ")");
        }

        IEnumerator Shield()
        {
            Expect(Use(B, "tinsel_shield"), "shield Use() returned false");
            Expect(Has(B, StatusKind.shielded), "shield status missing");
            Use(A, "snowball");
            yield return new WaitForSeconds(0.6f);
            Expect(!Has(B, StatusKind.stunned), "shielded target was stunned");
            Expect(!Has(B, StatusKind.shielded), "shield did not break");
            Expect(mm.Carrier == B, "shielded carrier lost the gift");
        }

        IEnumerator ShieldSteal()
        {
            Use(B, "tinsel_shield");
            mm.OnPlayersTouch(A, B);
            yield return null;
            Expect(mm.Carrier == B, "steal went through the shield");
            Expect(!Has(B, StatusKind.shielded), "shield did not break on block");
        }

        IEnumerator Eggnog() { Expect(Use(A, "eggnog"), "Use() returned false"); yield return null; Expect(Has(A, StatusKind.sped), "user not sped"); }

        IEnumerator Bell()
        {
            Expect(Use(A, "reindeer_bell"), "Use() returned false"); yield return null;
            Expect(Has(A, StatusKind.sped) && Has(A2, StatusKind.sped), "team not sped");
            Expect(!Has(B, StatusKind.sped), "enemy got sped too");
        }

        IEnumerator IcePatch()
        {
            Expect(Use(A, "ice_patch"), "Use() returned false");
            Place(B, (Vector2)A.transform.position + Vector2.right * 0.8f);
            yield return new WaitForSeconds(0.1f);
            Expect(Has(B, StatusKind.on_ice), "enemy on the patch not on ice");
            Expect(!Has(A, StatusKind.on_ice), "owner slides on own patch");
        }

        IEnumerator Mistletoe()
        {
            Expect(Use(A, "mistletoe_trap"), "Use() returned false");
            var trapPos = (Vector2)A.transform.position;
            Place(A, trapPos + Vector2.left * 3f);
            yield return new WaitForSeconds(0.6f); // arm delay
            Place(B, trapPos);
            yield return new WaitForSeconds(0.1f);
            Expect(Has(B, StatusKind.frozen), "enemy not frozen");
            Expect(mm.Carrier != B, "frozen carrier kept the gift");
        }

        IEnumerator Sack()
        {
            mm.gift.SetCarrier(A); A.GetComponent<PlayerStatus>().Remove(StatusKind.grace);
            Expect(Use(A, "santa_sack"), "Use() returned false while carrying");
            Expect(Has(A, StatusKind.sacked), "sacked status missing");
            mm.OnPlayersTouch(B, A);
            yield return null;
            Expect(mm.Carrier == A, "sacked carrier got stolen from");
        }

        IEnumerator SackNotCarrier()
        {
            var inv = A.GetComponent<PlayerInventory>(); inv.itemId = null; inv.Give("santa_sack");
            Expect(!inv.Use(), "sack used without the gift");
            Expect(inv.itemId == "santa_sack", "sack consumed without effect");
            yield return null;
        }

        IEnumerator Pass()
        {
            mm.gift.SetCarrier(A); Place(B, new Vector2(40, 28));
            Expect(mm.Pass(A), "Pass() returned false");
            Expect(mm.gift.state == Gift.State.InAir, "gift not in the air");
            yield return new WaitForSeconds(1.3f); // 12 u pass flies 0.4 s + 0.04 s per unit
            Expect(mm.gift.state != Gift.State.InAir, "gift never landed");
        }

        IEnumerator TouchSteal()
        {
            mm.OnPlayersTouch(A, B);
            yield return null;
            Expect(mm.Carrier == A, "gift did not move to the attacker");
            Expect(Has(B, StatusKind.stunned), "victim not stunned");
            Expect(Has(A, StatusKind.grace), "thief has no grace");
        }
    }
}
