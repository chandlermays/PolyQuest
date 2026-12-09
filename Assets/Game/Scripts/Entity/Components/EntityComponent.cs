using UnityEngine;
//---------------------------------

namespace PolyQuest.Components
{
    /* -------------------------------------------------------------------------------------------------
     * Role: Serves as a base class for all entity-related components, providing common references.     *
     *                                                                                                  *
     * Responsibilities:                                                                                *
     *      - Provides access to core Unity components.                                                 *
     *      - Ensures required components are assigned and available for derived classes.               *
     *      - Establishes a consistent initialization pattern for entity components.                    *
     *      - Supports extension by specialized components.                                             *
     * ------------------------------------------------------------------------------------------------ */
    public abstract class EntityComponent : MonoBehaviour
    {
        public GameObject Owner { get; private set; }
        public Transform Transform { get; private set; }
        public Animator Animator { get; private set; }

        /*----------------------------------------------------------------
        | --- Awake: Called when the script instance is being loaded --- |
        ----------------------------------------------------------------*/
        protected virtual void Awake()
        {
            Owner = gameObject;
            Transform = transform;
            Animator = GetComponent<Animator>();

            Utilities.CheckForNull(Animator, nameof(Animator));
        }
    }
}