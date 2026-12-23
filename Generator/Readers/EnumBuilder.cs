using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Efrpg.Filtering;

namespace Efrpg.Readers
{
    // Transforms the raw enum rows returned by the efrpg tool into Enumeration/EnumerationMember objects, applying
    // the same casing, grouping and description rules the readers applied before they moved to the separate efrpg
    // tool repository. Stays on the Generator (T4) side because it needs Inflector, which the tool does not have.
    public static class EnumBuilder
    {
        private static readonly Regex RemoveNonAlphaNumeric = new Regex(@"[^\w\d\s_-]", RegexOptions.Compiled);
        private static readonly Regex Whitespace = new Regex(@"\s+", RegexOptions.Compiled);

        public static List<Enumeration> Build(List<EnumerationSettings> specs, List<RawEnum> rawEnums)
        {
            var result = new List<Enumeration>();
            if (specs == null || rawEnums == null)
                return result;

            var byIndex = new Dictionary<int, RawEnum>();
            foreach (var re in rawEnums)
                byIndex[re.Index] = re;

            for (var index = 0; index < specs.Count; index++)
            {
                RawEnum rawEnum;
                if (!byIndex.TryGetValue(index, out rawEnum))
                    continue;

                var e = specs[index];
                var enumDict = new Dictionary<string, List<EnumerationMember>>();

                foreach (var rawRow in rawEnum.Rows)
                {
                    var name = (rawRow.Name ?? string.Empty).Trim();
                    if (string.IsNullOrEmpty(name))
                        continue;

                    var group = string.Empty;
                    if (!string.IsNullOrEmpty(e.GroupField))
                    {
                        group = CleanName((rawRow.Group ?? string.Empty).Trim());
                    }

                    if (!enumDict.ContainsKey(group))
                        enumDict.Add(group, new List<EnumerationMember>());

                    name = CleanName(name);
                    if (string.IsNullOrEmpty(name))
                        continue;

                    var value = (rawRow.Value ?? string.Empty).Trim();
                    if (string.IsNullOrEmpty(value))
                        continue;

                    var allValues = new Dictionary<string, object>();
                    foreach (var kv in rawRow.AllValues)
                        allValues[kv.Key] = kv.Value;

                    var description = string.Empty;
                    if (!string.IsNullOrEmpty(e.DescriptionField) && allValues.ContainsKey(e.DescriptionField))
                    {
                        var descObj = allValues[e.DescriptionField];
                        if (descObj != null)
                            description = descObj.ToString().Trim();
                    }

                    if (string.IsNullOrEmpty(description) && e.GenerateDescriptionFromName)
                        description = Inflector.ToHumanCase(Inflector.AddUnderscores(name));

                    // "In Progress" and "InProgress" are two rows, but only one name
                    var key = NamingHelper.MakeUnique(ToIdentifier(name), enumDict[group].Select(x => x.Key).ToList());
                    var member = new EnumerationMember(key, value, allValues);
                    if (!string.IsNullOrEmpty(description))
                        member.Attributes.Add("[Description(\"" + CSharpString.Escape(description) + "\")]");

                    enumDict[group].Add(member);
                }

                foreach (var v in enumDict)
                {
                    if (v.Value.Any())
                        result.Add(new Enumeration(ToIdentifier(e.Name.Replace("{GroupField}", v.Key)), v.Value));
                }
            }

            return result;
        }

        // The member this text would be given in a generated enum
        public static string MemberName(string text)
        {
            return ToIdentifier(CleanName(text.Trim()));
        }

        private static string CleanName(string name)
        {
            name = RemoveNonAlphaNumeric.Replace(name, string.Empty);
            return (Settings.UsePascalCaseForEnumMembers ? Inflector.ToTitleCase(name) : name).Replace(" ", string.Empty).Trim();
        }

        private static string ToIdentifier(string name)
        {
            name = Whitespace.Replace(name, string.Empty).Replace('-', '_');
            if (name.Length > 0 && char.IsDigit(name[0]))
                return "C" + name; // As NamingHelper.CleanUp does for a table or column

            // The list also holds Task, which is a perfectly good name for an enum member
            return name.Length > 0 && char.IsLower(name[0]) && NamingHelper.ReservedKeywords.Contains(name) ? "@" + name : name;
        }
    }
}
