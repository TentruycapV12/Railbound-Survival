using UnityEngine;

namespace TrainSimulator.Player
{
    /// <summary>
    /// Keeps an animated character's lower foot on the ground.
    /// The character's clips were authored at different heights (the idle pose hovers, walk and run
    /// sink), so after each animation update the model is shifted vertically until the lower ankle
    /// sits at its normal height above this object's position, which is the ground under the player.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class AvatarFootGrounder : MonoBehaviour
    {
        [SerializeField] private Transform model;
        [SerializeField] private Transform leftFoot;
        [SerializeField] private Transform rightFoot;

        [Tooltip("Height of the ankle bone above the sole, in metres.")]
        [SerializeField] private float ankleHeight = 0.1f;

        public void Configure(Transform modelRoot, Transform left, Transform right, float ankle)
        {
            model = modelRoot;
            leftFoot = left;
            rightFoot = right;
            ankleHeight = ankle;
        }

        private void LateUpdate()
        {
            if (model == null || leftFoot == null || rightFoot == null) return;

            float lowestAnkle = Mathf.Min(leftFoot.position.y, rightFoot.position.y);
            float correction = (transform.position.y + ankleHeight) - lowestAnkle;
            if (Mathf.Abs(correction) > 0.0005f)
            {
                model.position += Vector3.up * correction;
            }
        }
    }
}
