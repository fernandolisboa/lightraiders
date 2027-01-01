using System;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace LightRaiders.Core
{
    /// <summary>Why a saved profile could not be used.</summary>
    public enum ProfileProblem
    {
        None,
        Damaged,
        /// <summary>A newer version of the game wrote it.</summary>
        NewerVersion
    }

    /// <summary>A profile as text. XML, because Unity and .NET both read it without a package.</summary>
    public static class ProfileFormat
    {
        /// <summary>Raise it for anything an older build cannot read, a new item included.</summary>
        public const int Version = 1;

        /// <summary>Far above any stack. A damaged count could otherwise open slots until the memory runs out.</summary>
        private const int MaxCount = 10000;

        public static string Write(Profile profile)
        {
            var root = new XElement("profile",
                new XAttribute("version", Version),
                new XAttribute("lumens", profile.Lumens.Amount),
                new XAttribute("raidsStarted", profile.RaidsStarted),
                new XElement("stash", profile.Stash.Slots.Select(WriteStack)));
            if (profile.IsInRaid)
                root.Add(new XElement("brought", profile.Brought.Select(WriteStack)));

            return root.ToString();
        }

        /// <summary>
        /// A raid still in progress in the text was cut short by a crash, so what was brought is back in the Stash. The
        /// profile is null if there is a problem.
        /// </summary>
        public static ProfileProblem Read(string text, out Profile profile)
        {
            profile = null;
            try
            {
                XElement root = XElement.Parse(text);
                int version = (int)root.Attribute("version");
                if (version > Version)
                    return ProfileProblem.NewerVersion;
                if (version < 1 || root.Name != "profile")
                    return ProfileProblem.Damaged;

                XElement[] parts = Elements(root, "stash", "brought");
                if (parts.Count(part => part.Name == "stash") != 1 || parts.Count(part => part.Name == "brought") > 1)
                    return ProfileProblem.Damaged;

                var stash = new Stash();
                foreach (ItemStack stack in ReadStacks(root.Element("stash")))
                    stash.Add(stack);

                var read = new Profile(
                    stash,
                    new LumenBalance((long)root.Attribute("lumens")),
                    (int)root.Attribute("raidsStarted"),
                    root.Element("brought") is XElement brought ? ReadStacks(brought) : null);
                read.FinishRaid(RaidResult.ConnectionLost(read.RaidsStarted));

                profile = read;
                return ProfileProblem.None;
            }
            catch (Exception exception) when (
                exception is XmlException || exception is FormatException || exception is OverflowException
                || exception is ArgumentException)
            {
                return ProfileProblem.Damaged;
            }
        }

        private static XElement WriteStack(ItemStack stack)
        {
            var element = new XElement("item", new XAttribute("id", (int)stack.Id), new XAttribute("count", stack.Count));
            if (stack.Rounds > 0)
                element.Add(new XAttribute("rounds", stack.Rounds));
            return element;
        }

        private static ItemStack[] ReadStacks(XElement parent) => Elements(parent, "item").Select(ReadStack).ToArray();

        /// <summary>Anything unexpected is damage: skipping it would lose an item without a word.</summary>
        private static XElement[] Elements(XElement parent, params string[] names) =>
            parent.Nodes()
                .Select(node => node is XElement element && names.Contains(element.Name.ToString())
                    ? element
                    : throw new FormatException($"Unexpected in {parent.Name}: {node}"))
                .ToArray();

        private static ItemStack ReadStack(XElement element)
        {
            var id = (ItemId)checked((byte)(int)element.Attribute("id"));
            var count = (int)element.Attribute("count");
            if (count > MaxCount)
                throw new FormatException($"Too many: {count}");
            // Tuning may have made the magazine smaller since the save.
            int rounds = Math.Min((int?)element.Attribute("rounds") ?? 0, ItemCatalog.Get(id).Magazine);
            return new ItemStack(id, count, rounds);
        }
    }
}
