using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using LocalMods;

namespace FarmStoryTweaks
{
    internal sealed class FlowerEnglishShape
    {
        private const string Namespace = "AgriExpansion.";
        private readonly List<FieldInfo> fields = new List<FieldInfo>();
        private readonly List<MethodBase> methods = new List<MethodBase>();

        internal IReadOnlyList<FieldInfo> Fields => fields;
        internal IReadOnlyList<MethodBase> Methods => methods;
        internal Func<bool> IsEnglish { get; }

        internal FlowerEnglishShape(Func<string, Type> find)
        {
            Type flower = RequireClass(find(Namespace + "Flower"), "Flower");
            Type view = RequireClass(find(Namespace + "FlowerView"), "FlowerView");
            Type farm = RequireClass(find(Namespace + "AgriFarm"), "AgriFarm");
            Type text = RequireClass(find(Namespace + "AgriText"), "AgriText");
            if (!flower.IsAbstract || !flower.IsSealed || !typeof(UnityEngine.MonoBehaviour).IsAssignableFrom(view))
                throw Changed("Flower or FlowerView type");

            ReadFields(flower, "Forms", "Spells", "voices", "caress", "play");
            ReadFields(view, "places", "tabs", "info");

            MethodInfo plot = farm.GetTypeInfo().DeclaredMethods.SingleOrDefault(method =>
                method.Name == "PlotStatus"
                && MemberShape.Method(method, typeof(string), false, false, typeof(GameItem)));
            if (plot == null || plot.GetMethodBody() == null)
                throw Changed("AgriFarm.PlotStatus(GameItem)");

            PropertyInfo language = text.GetTypeInfo().GetDeclaredProperty("IsEnglish");
            if (!MemberShape.Property(language, typeof(bool), true, true, true))
                throw Changed("AgriText.IsEnglish");
            IsEnglish = (Func<bool>)language.GetGetMethod().CreateDelegate(typeof(Func<bool>));

            ReadMethods(flower);
            ReadMethods(view);
            methods.Add(plot);
        }

        internal static Type Find(string name)
        {
            Type type = name switch
            {
                Namespace + "Flower" => AccessTools.TypeByName("AgriExpansion.Flower"),
                Namespace + "FlowerView" => AccessTools.TypeByName("AgriExpansion.FlowerView"),
                Namespace + "AgriFarm" => AccessTools.TypeByName("AgriExpansion.AgriFarm"),
                Namespace + "AgriText" => AccessTools.TypeByName("AgriExpansion.AgriText"),
                _ => null
            };
            return type?.Assembly.GetName().Name == "AgriExpansion" ? type : null;
        }

        private static Type RequireClass(Type type, string name) =>
            type != null && type.IsClass && !type.IsGenericType ? type : throw Changed(name);

        private void ReadFields(Type type, params string[] names)
        {
            foreach (string name in names)
            {
                FieldInfo field = type.GetTypeInfo().GetDeclaredField(name);
                if (!MemberShape.Field(field, typeof(string[]), true) || !field.IsInitOnly)
                    throw Changed(type.Name + "." + name);
                fields.Add(field);
            }
        }

        private void ReadMethods(Type type)
        {
            if (type.IsGenericType)
                throw Changed(type.Name);
            TypeInfo members = type.GetTypeInfo();
            foreach (ConstructorInfo constructor in members.DeclaredConstructors)
                if (!constructor.IsStatic && constructor.GetMethodBody() != null)
                    methods.Add(constructor);
            foreach (MethodInfo method in members.DeclaredMethods)
            {
                if (method.IsGenericMethod)
                    throw Changed(type.Name + "." + method.Name);
                if (method.GetMethodBody() != null)
                    methods.Add(method);
            }
            foreach (Type nested in members.DeclaredNestedTypes)
                ReadMethods(nested);
        }

        private static InvalidOperationException Changed(string member) =>
            new InvalidOperationException("Missing or changed Farm Story member: " + member + ".");
    }
}
