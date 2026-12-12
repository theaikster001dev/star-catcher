using UnityEngine;

namespace Fuseblock
{
    /// <summary>Points out the moving pieces of the frame, so the bicycle script can turn them.</summary>
    public class BikeFrame : MonoBehaviour
    {
        [Tooltip("Turns the fork, front wheel and handlebars together.")]
        public Transform steerPivot;
        [Tooltip("The cranks and pedals.")]
        public Transform crank;
        public AttachPoint frontAxle;
        public AttachPoint rearAxle;
    }
}
