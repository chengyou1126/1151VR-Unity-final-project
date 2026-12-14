using UnityEngine;
using UnityEngine.UI;
using System.Collections;

// 三張牌同局不重複。物件隨 PastLab 建立與卸載，重生保留抽牌進度。
[DefaultExecutionOrder(-30)]
public class FateDeck : MonoBehaviour
{
    enum Card { Shield, Bomb, Coin }
    readonly Card[] cards = { Card.Shield, Card.Bomb, Card.Coin };
    int drawn;
    bool shield;
    float readyAt;
    Text notice, status;
    Image noticePanel;
    Material blastMaterial;
    float noticeUntil;

    public static FateDeck Current { get; private set; }
    bool ShieldReady => shield && Time.time >= readyAt;

    void Awake()
    {
        Current = this;
        for (int i = cards.Length - 1; i > 0; i--)
        {
            int other = Random.Range(0, i + 1);
            (cards[i], cards[other]) = (cards[other], cards[i]);
        }
        var hud = UIManager.Instance.Root.Find("HUD");
        noticePanel = UIFactory.Panel(hud, "FateNoticePanel", new Color32(18, 12, 17, 245));
        noticePanel.raycastTarget = false;
        UIFactory.Place(noticePanel.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 285), new Vector2(1240, 140));
        notice = UIFactory.Label(noticePanel.transform, "FateDraw", "", 36, new Color32(255, 107, 107, 255), TextAnchor.MiddleCenter);
        notice.fontStyle = FontStyle.Bold;
        UIFactory.Stretch(notice.rectTransform, 28, 12, 28, 12);
        noticePanel.gameObject.SetActive(false);
        status = UIFactory.Label(hud, "FateStatus", "", 26, UIFactory.Cyan, TextAnchor.UpperRight);
        UIFactory.Place(status.rectTransform, Vector2.one, Vector2.one, new Vector2(-40, -100), new Vector2(650, 95), Vector2.one);
        status.gameObject.AddComponent<Outline>();
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
        if (blastMaterial != null) Destroy(blastMaterial);
        if (noticePanel != null) Destroy(noticePanel.gameObject);
        if (status != null) Destroy(status.gameObject);
    }

    public void Announce(string message, float seconds = 5f)
    {
        notice.text = message;
        noticePanel.gameObject.SetActive(true);
        noticeUntil = Time.time + seconds;
    }

    public void Draw(Vector3 origin)
    {
        if (drawn >= cards.Length) return;
        switch (cards[drawn++])
        {
            case Card.Shield:
                shield = true;
                Announce("命運・守護盾牌\n守衛進入 1 公尺內會自動凍結 3 秒。盾牌冷卻 60 秒。");
                break;
            case Card.Bomb:
                Announce("命運・定時炸彈\n3 秒後爆炸！立刻離開標記 3 公尺，否則失去一條命。");
                StartCoroutine(Detonate(origin));
                break;
            case Card.Coin:
                var gm = GameManager.Instance;
                if (Random.Range(0, 2) == 0)
                {
                    gm.GainLife();
                    Announce("命運・幸運面\n獲得一條命，目前有 " + gm.Data.lives + " 條命。");
                }
                else
                {
                    gm.Data.doubleNextCatch = true;
                    Announce("命運・厄運面\n下一次被守衛抓住時會扣兩條命。");
                }
                break;
        }
    }

    void Update()
    {
        var gm = GameManager.Instance;
        var player = PlayerCheckpoint.Instance;
        if (gm.State != GameState.Playing || gm.Mode != InputMode.Gameplay || player == null) return;
        if (ShieldReady)
        {
            bool hit = false;
            foreach (var guard in LevelManager.Current.guards)
            {
                if (guard == null || !guard.isActiveAndEnabled ||
                    !guard.WithinShield(player.transform.position + Vector3.up * .9f)) continue;
                guard.Freeze(3f);
                hit = true;
            }
            if (hit)
            {
                readyAt = Time.time + 60f;
                UIManager.Instance.Flash(new Color(.15f, .75f, 1f, .3f), .4f);
            }
        }
        int remaining = Mathf.Max(0, Mathf.CeilToInt(readyAt - Time.time));
        string shieldText = !shield ? "" : (remaining == 0 ? "盾牌就緒" : "盾牌冷卻 " + remaining + " 秒");
        status.text = shieldText + (gm.Data.doubleNextCatch ? "\n厄運：下次被捕扣兩條命" : "");
        if (noticePanel.gameObject.activeSelf && Time.time >= noticeUntil) noticePanel.gameObject.SetActive(false);
    }

    IEnumerator Detonate(Vector3 origin)
    {
        var marker = new GameObject("命運炸彈");
        marker.transform.SetParent(transform, true);
        marker.transform.position = origin + Vector3.up * .06f;
        var ring = marker.AddComponent<LineRenderer>();
        blastMaterial = new Material(Shader.Find("Sprites/Default"));
        ring.sharedMaterial = blastMaterial;
        ring.useWorldSpace = false;
        ring.loop = true;
        ring.widthMultiplier = .09f;
        ring.positionCount = 72;
        for (int i = 0; i < ring.positionCount; i++)
        {
            float a = i * 2f * Mathf.PI / ring.positionCount;
            ring.SetPosition(i, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 3f);
        }
        for (float elapsed = 0; elapsed < 3f; elapsed += Time.deltaTime)
        {
            ring.startColor = ring.endColor = Color.Lerp(Color.red, Color.yellow, Mathf.PingPong(elapsed * 3f, 1f));
            yield return null;
        }
        ring.enabled = false;
        var fx = marker.AddComponent<ParticleSystem>();
        fx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = fx.main;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.25f, .65f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7f);
        main.startSize = new ParticleSystem.MinMaxCurve(.12f, .42f);
        main.startColor = new ParticleSystem.MinMaxGradient(Color.yellow, new Color(1f, .2f, .03f));
        var emission = fx.emission;
        emission.enabled = false;
        var shape = fx.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = .35f;
        fx.GetComponent<ParticleSystemRenderer>().sharedMaterial = blastMaterial;
        fx.Play();
        fx.Emit(90);
        AudioManager.Play(Sfx.Alarm);
        var player = PlayerCheckpoint.Instance;
        if (player != null && (player.transform.position - origin).sqrMagnitude <= 9f &&
            GameManager.Instance.State == GameState.Playing)
        {
            UIManager.Instance.Flash(new Color(1f, .25f, .05f, .65f), .6f);
            GameManager.Instance.LoseLife(LifeLossReason.Blast);
        }
        yield return new WaitForSecondsRealtime(1f);
        Destroy(marker);
    }
}
