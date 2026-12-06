using System;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;

namespace AcademiaMods
{
    internal static class Fast
    {
        private static DynamicMethod NewDm(string name, Type ret, Type[] args)
        {
            return new DynamicMethod("AMM_" + name, ret, args, typeof(Fast).Module, true);
        }

        private static bool CanEmitOn(Type declaring)
        {
            return declaring != null && !declaring.IsValueType && !declaring.ContainsGenericParameters;
        }

        private static void EmitThis(ILGenerator il, Type t)
        {
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Castclass, t);
        }

        private static void EmitCall(ILGenerator il, MethodInfo m)
        {
            il.Emit(m.IsVirtual ? OpCodes.Callvirt : OpCodes.Call, m);
        }

        public static Func<object, T> Getter<T>(FieldInfo f, bool fast)
        {
            if (fast && !f.IsStatic && CanEmitOn(f.DeclaringType)
                && (f.FieldType == typeof(T) || (typeof(T) == typeof(object))))
            {
                try
                {
                    DynamicMethod dm = NewDm("get_" + f.Name, typeof(T), new Type[] { typeof(object) });
                    ILGenerator il = dm.GetILGenerator();
                    EmitThis(il, f.DeclaringType);
                    il.Emit(OpCodes.Ldfld, f);
                    if (typeof(T) == typeof(object) && f.FieldType.IsValueType) il.Emit(OpCodes.Box, f.FieldType);
                    il.Emit(OpCodes.Ret);
                    return (Func<object, T>)dm.CreateDelegate(typeof(Func<object, T>));
                }
                catch { }
            }
            return delegate (object o) { return (T)f.GetValue(o); };
        }

        public static Action<object, T> Setter<T>(FieldInfo f, bool fast)
        {
            if (fast && !f.IsStatic && CanEmitOn(f.DeclaringType) && f.FieldType == typeof(T))
            {
                try
                {
                    DynamicMethod dm = NewDm("set_" + f.Name, typeof(void), new Type[] { typeof(object), typeof(T) });
                    ILGenerator il = dm.GetILGenerator();
                    EmitThis(il, f.DeclaringType);
                    il.Emit(OpCodes.Ldarg_1);
                    il.Emit(OpCodes.Stfld, f);
                    il.Emit(OpCodes.Ret);
                    return (Action<object, T>)dm.CreateDelegate(typeof(Action<object, T>));
                }
                catch { }
            }
            return delegate (object o, T v) { f.SetValue(o, v); };
        }

        public static Action<object> Caller(MethodInfo m, bool fast)
        {
            if (fast && !m.IsStatic && CanEmitOn(m.DeclaringType) && m.GetParameters().Length == 0)
            {
                try
                {
                    DynamicMethod dm = NewDm("call_" + m.Name, typeof(void), new Type[] { typeof(object) });
                    ILGenerator il = dm.GetILGenerator();
                    EmitThis(il, m.DeclaringType);
                    EmitCall(il, m);
                    if (m.ReturnType != typeof(void)) il.Emit(OpCodes.Pop);
                    il.Emit(OpCodes.Ret);
                    return (Action<object>)dm.CreateDelegate(typeof(Action<object>));
                }
                catch { }
            }
            return delegate (object o) { InvokeUnwrapped(m, o, null); };
        }

        public static Func<object, object> CallerRet(MethodInfo m, bool fast)
        {
            if (fast && !m.IsStatic && CanEmitOn(m.DeclaringType) && m.GetParameters().Length == 0 && m.ReturnType != typeof(void))
            {
                try
                {
                    DynamicMethod dm = NewDm("callr_" + m.Name, typeof(object), new Type[] { typeof(object) });
                    ILGenerator il = dm.GetILGenerator();
                    EmitThis(il, m.DeclaringType);
                    EmitCall(il, m);
                    if (m.ReturnType.IsValueType) il.Emit(OpCodes.Box, m.ReturnType);
                    il.Emit(OpCodes.Ret);
                    return (Func<object, object>)dm.CreateDelegate(typeof(Func<object, object>));
                }
                catch { }
            }
            return delegate (object o) { return InvokeUnwrapped(m, o, null); };
        }

        public static Action<object, A> Caller1<A>(MethodInfo m, bool fast)
        {
            ParameterInfo[] ps = m.GetParameters();
            if (fast && !m.IsStatic && CanEmitOn(m.DeclaringType) && ps.Length == 1 && ps[0].ParameterType == typeof(A))
            {
                try
                {
                    DynamicMethod dm = NewDm("call1_" + m.Name, typeof(void), new Type[] { typeof(object), typeof(A) });
                    ILGenerator il = dm.GetILGenerator();
                    EmitThis(il, m.DeclaringType);
                    il.Emit(OpCodes.Ldarg_1);
                    EmitCall(il, m);
                    if (m.ReturnType != typeof(void)) il.Emit(OpCodes.Pop);
                    il.Emit(OpCodes.Ret);
                    return (Action<object, A>)dm.CreateDelegate(typeof(Action<object, A>));
                }
                catch { }
            }
            return delegate (object o, A a) { InvokeUnwrapped(m, o, new object[] { a }); };
        }

        private static object InvokeUnwrapped(MethodInfo m, object o, object[] args)
        {
            try { return m.Invoke(o, args); }
            catch (TargetInvocationException e)
            {
                if (e.InnerException != null) throw e.InnerException;
                throw;
            }
        }
    }
}
