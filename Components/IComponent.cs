using System;
using System.Collections.Generic;
using System.Text;

namespace FoilwalkerTracker.Components
{
    internal interface IComponent : IDisposable
    {
        /// <summary>
        /// Called within the draw section of the main window.
        /// </summary>
        void Draw();
    }
}
