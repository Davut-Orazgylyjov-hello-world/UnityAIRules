using System;

namespace DayZeroStudio.UnityAIRules.Core
{
    public static class Guard
    {
        public static void RequireNotNull(object value, string name)
        {
            if (value == null)
                throw new ArgumentNullException(name);
        }
    }
}
