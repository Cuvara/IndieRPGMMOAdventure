namespace TestLab
{
    using System;
    using System.Collections.Generic;
    using Cuvara.UIToolkit.Flow;

    /// <summary>The model rule of the screen capture: only a string model can be given on the command line or in a plan.</summary>
    public static class ScreenModelCheck
    {
        /// <summary>
        /// Whether a presenter of this type can be pushed with a string model. False, with an error
        /// that names the model type the presenter does take (or says it takes none).
        /// </summary>
        public static bool TryAcceptString(Type presenter, string key, out string error)
        {
            error = null;
            if (presenter == null)
            {
                throw new ArgumentNullException(nameof(presenter));
            }

            var modeled = new List<string>();
            foreach (Type iface in presenter.GetInterfaces())
            {
                if (!iface.IsGenericType || iface.GetGenericTypeDefinition() != typeof(IUIToolkitScreenPresenter<>))
                {
                    continue;
                }

                // The interface is contravariant (in TModel): a presenter of a base type accepts a string too.
                Type model = iface.GetGenericArguments()[0];
                if (model.IsAssignableFrom(typeof(string)))
                {
                    return true;
                }

                modeled.Add(model.Name);
            }

            error = modeled.Count == 0
                ? $"screen '{key}' ({presenter.Name}) takes no model, so '=<model>' cannot be given"
                : $"screen '{key}' ({presenter.Name}) takes a model of type {string.Join(", ", modeled)}, not string; only a string model can be given";
            return false;
        }
    }
}
