using System;
using System.Reflection;

namespace RdpClientPro.Services
{
    /// <summary>
    /// Безопасная установка свойств на COM-объектах (AdvancedSettings/SecuredSettings
    /// RDP ActiveX-контрола) по имени через позднее связывание (IDispatch).
    ///
    /// Причина: набор доступных свойств/версий интерфейсов (IMsRdpClientAdvancedSettings,
    /// ...AdvancedSettings2..9 и т.п.) зависит от версии mstscax.dll на машине, где
    /// генерируются interop-сборки (см. scripts/generate-interop.ps1), и может отличаться
    /// между версиями Windows. Раннее (строго типизированное) связывание означало бы, что
    /// опечатка в редко используемом свойстве ломает сборку целиком или падает в рантайме
    /// на машине с другой версией контрола. Reflection/IDispatch-вызов просто тихо
    /// пропускает свойство, если его нет — значение останется "по умолчанию" у ActiveX.
    /// </summary>
    public static class ComReflectionHelper
    {
        public static bool TrySet(object target, string propertyName, object value)
        {
            if (target == null) return false;
            try
            {
                target.GetType().InvokeMember(
                    propertyName,
                    BindingFlags.SetProperty | BindingFlags.Public | BindingFlags.Instance,
                    null, target, new[] { value });
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static object TryGet(object target, string propertyName)
        {
            if (target == null) return null;
            try
            {
                return target.GetType().InvokeMember(
                    propertyName,
                    BindingFlags.GetProperty | BindingFlags.Public | BindingFlags.Instance,
                    null, target, null);
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static object TryCall(object target, string methodName, params object[] args)
        {
            if (target == null) return null;
            try
            {
                return target.GetType().InvokeMember(
                    methodName,
                    BindingFlags.InvokeMethod | BindingFlags.Public | BindingFlags.Instance,
                    null, target, args);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
