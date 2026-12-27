using UnityEngine;

namespace FuzzySlippers.RetroConsole
{
    /// <summary>
    /// Plays an Animator at a low, steady frame rate, like the hand-packed animation data of the era.
    /// The game itself keeps running at full speed. Not meant for root motion or IK that must react every frame.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    [AddComponentMenu("Retro Console Kit/Retro Animation Stepper")]
    public sealed class RetroAnimationStepper : MonoBehaviour
    {
        [Range(4, 30)] public int framesPerSecond = 15;

        Animator animator;
        float pending;

        void Awake() => animator = GetComponent<Animator>();

        void OnEnable()
        {
            // Spread characters out, so a crowd does not step in unison.
            pending = Random.value / framesPerSecond;
            animator.enabled = false;
        }

        void OnDisable()
        {
            if (animator != null)
                animator.enabled = true;
        }

        void Update()
        {
            pending += Time.deltaTime;
            float step = 1f / framesPerSecond;
            if (pending < step)
                return;

            float advance = Mathf.Floor(pending / step) * step;
            pending -= advance;
            animator.Update(advance);
        }
    }
}
