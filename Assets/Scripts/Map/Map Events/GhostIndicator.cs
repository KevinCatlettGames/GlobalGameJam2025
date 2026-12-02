using UnityEngine;
using UnityEngine.Splines;

public class GhostIndicator : MonoBehaviour
{
    private SplineAnimate splineAnimate;
    public void FollowPath(SplineContainer splineContainer)
    {
        splineAnimate = GetComponent<SplineAnimate>();
        splineAnimate.Container = splineContainer;
        splineAnimate.Play();
        Invoke(nameof(StopMovement), splineAnimate.Duration * (1f - splineAnimate.StartOffset));
    }
    private void StopMovement()
    {
        splineAnimate.Pause();
    }
    public void End()
    {
        CancelInvoke();
        Destroy(gameObject);
    }
}
