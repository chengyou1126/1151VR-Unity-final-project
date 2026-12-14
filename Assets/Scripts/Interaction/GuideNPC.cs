using UnityEngine;

/// <summary>Guide 引導人。按 A 可以重新聽提示。</summary>
public class GuideNPC : MonoBehaviour, IInteractable
{
    public string speakerName = "Guide";
    public string[] hintLines = { "找到另外半張照片，把它和你手上的拼起來。" };

    public string GetInteractionText() { return "與 Guide 對話"; }

    public void FacePlayer()
    {
        var player = PlayerCheckpoint.Instance;
        if (player == null) return;
        Vector3 direction = player.transform.position - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(direction);
    }

    public void Interact()
    {
        FacePlayer();
        UIManager.Instance.Say(speakerName, hintLines);
    }
}
