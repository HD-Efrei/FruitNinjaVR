using TMPro;
using UnityEngine;

public sealed class PreviewScoreCounter : MonoBehaviour
{
    public FruitSpawnerManager spawner;
    public TMP_Text scoreText;
    public TMP_Text bonusLabel;
    public Collider resetButton;

    public int Score { get; private set; }
    private float nextResetTime;
    private int displayedBonus = int.MinValue;
    private int BonusPoints => spawner != null ? spawner.bonusFruitPoints : 5;

    private void Start()
    {
        RefreshScore();
        RefreshBonusLabel();
    }

    private void Update() => RefreshBonusLabel();

    private void RefreshBonusLabel()
    {
        int points = ReusableProjectile.GetScoreValue(ReusableProjectile.ProjectileKind.BonusFruit, BonusPoints);
        if (bonusLabel == null || displayedBonus == points) return;
        bonusLabel.text = "+" + points;
        displayedBonus = points;
    }

    public void RegisterCut(ReusableProjectile.ProjectileKind kind)
    {
        int points = ReusableProjectile.GetScoreValue(kind, BonusPoints);
        Score = Mathf.Max(0, Score + points);
        RefreshScore();
    }

    public bool TryReset(GameObject target)
    {
        if (resetButton == null || target != resetButton.gameObject) return false;
        if (Time.unscaledTime >= nextResetTime)
        {
            ResetScore();
            nextResetTime = Time.unscaledTime + 0.35f;
        }
        return true;
    }

    public void ResetScore()
    {
        Score = 0;
        RefreshScore();
    }

    private void RefreshScore()
    {
        if (scoreText != null) scoreText.text = "Score : " + Score;
    }
}
