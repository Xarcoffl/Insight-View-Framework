using UnityEngine;

namespace Xarc.InsightView
{
    /// <summary>
    /// Connects any <see cref="IExplodeInputProvider"/> to an <see cref="ExplodedObjectController"/>.
    /// </summary>
    public class ExplodeCommandRouter : MonoBehaviour
    {
        [SerializeField] private ExplodedObjectController controller;
        [SerializeField] private MonoBehaviour inputProviderBehaviour;

        private IExplodeInputProvider inputProvider;

        public void Configure(ExplodedObjectController targetController, MonoBehaviour providerBehaviour)
        {
            controller = targetController;
            inputProviderBehaviour = providerBehaviour;
        }

        private void Awake()
        {
            if (controller == null)
                controller = GetComponent<ExplodedObjectController>();

            inputProvider = inputProviderBehaviour as IExplodeInputProvider ?? GetComponent<IExplodeInputProvider>();
        }

        private void OnEnable()
        {
            if (inputProvider != null)
                inputProvider.OnCommandTriggered += HandleCommand;
        }

        private void OnDisable()
        {
            if (inputProvider != null)
                inputProvider.OnCommandTriggered -= HandleCommand;
        }

        private void HandleCommand(ExplodeCommandAction action)
        {
            if (controller == null) return;

            switch (action)
            {
                case ExplodeCommandAction.Explode:
                    controller.Explode();
                    break;
                case ExplodeCommandAction.Implode:
                    controller.Implode();
                    break;
                case ExplodeCommandAction.RestoreBaseline:
                    controller.RestoreBaselineTransforms();
                    break;
            }
        }
    }
}
