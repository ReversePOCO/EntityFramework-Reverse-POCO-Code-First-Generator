using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
using Generator.Tests.Common;
using NUnit.Framework;

namespace Generator.Tests.Unit
{
    /// <summary>
    ///     Add - New Item offers an item template only to projects that match its ProjectType and TemplateGroupID, and one
    ///     template carries one of each. The extension shipped a single template targeting plain C# projects, so it was
    ///     offered in a class library and never in an ASP.NET Core Web App, which lists only the AspNetCore group (#904).
    ///     Each test names the registration one kind of C# project needs, copied from how Visual Studio registers its own
    ///     Text Template.
    /// </summary>
    /// <remarks>
    ///     These read the zips the VSIX project packages, because those are what the VSSDK turns into the template manifest
    ///     Visual Studio reads. A zip that exists on disk but is not a packaged Content item never reaches the user, so the
    ///     zips are found through the project file rather than by listing the folder.
    /// </remarks>
    [TestFixture]
    [Category(Constants.CI)]
    public class VsixItemTemplateTests
    {
        private const string VsixProjectFolder = "EntityFramework Reverse POCO Generator";

        private static readonly XNamespace MsBuild    = "http://schemas.microsoft.com/developer/msbuild/2003";
        private static readonly XNamespace VsTemplate = "http://schemas.microsoft.com/developer/vstemplate/2005";

        private static readonly string[] TargetingElements = { "ProjectType", "ProjectSubType", "TemplateGroupID", "ShowByDefault" };

        [Test]
        public void PackagedItemTemplates_SdkStyleCSharpProject_OffersTemplate()
        {
            var targeting = PackagedTemplateTargeting();

            Assert.That(targeting, Has.Member("ProjectType=CSharp"));
        }

        [Test]
        public void PackagedItemTemplates_AspNetCoreProject_OffersTemplate()
        {
            var targeting = PackagedTemplateTargeting();

            // ShowByDefault=false keeps this copy out of projects outside the group, which already get the plain C# one.
            Assert.That(targeting, Has.Member("ProjectType=CSharp TemplateGroupID=AspNetCore ShowByDefault=false"));
        }

        [Test]
        public void PackagedItemTemplates_ClassicAspNetProject_OffersTemplate()
        {
            var targeting = PackagedTemplateTargeting();

            Assert.That(targeting, Has.Member("ProjectType=Web ProjectSubType=CSharp"));
        }

        /// <summary>
        ///     One string per packaged template, listing the TemplateData elements that decide which projects offer it.
        /// </summary>
        private static List<string> PackagedTemplateTargeting()
        {
            var vsixProject = Path.Combine(RepositoryRoot(), VsixProjectFolder);
            var zips = PackagedTemplateZips(vsixProject);

            Assert.That(zips, Is.Not.Empty, "The VSIX project packages no item template zip.");

            return zips.SelectMany(zip => TemplateData(Path.Combine(vsixProject, zip))).Select(Targeting).ToList();
        }

        private static List<string> PackagedTemplateZips(string vsixProject)
        {
            var project = XDocument.Load(Path.Combine(vsixProject, VsixProjectFolder + ".csproj"));

            return project.Descendants(MsBuild + "Content")
                          .Where(c => string.Equals((string) c.Element(MsBuild + "IncludeInVSIX"), "true", StringComparison.OrdinalIgnoreCase))
                          .Select(c => (string) c.Attribute("Include"))
                          .Where(path => path.StartsWith(@"ItemTemplates\", StringComparison.OrdinalIgnoreCase) &&
                                         path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                          .ToList();
        }

        private static IEnumerable<XElement> TemplateData(string zipPath)
        {
            using (var archive = new ZipArchive(File.OpenRead(zipPath), ZipArchiveMode.Read))
            {
                var templates = archive.Entries.Where(e => e.FullName.EndsWith(".vstemplate", StringComparison.OrdinalIgnoreCase)).ToList();

                Assert.That(templates, Is.Not.Empty, zipPath + " contains no .vstemplate.");

                return templates.Select(entry =>
                {
                    using (var stream = entry.Open())
                        return XDocument.Load(stream).Root?.Element(VsTemplate + "TemplateData");
                }).ToList();
            }
        }

        private static string Targeting(XElement templateData)
        {
            return string.Join(" ", TargetingElements.Select(name => new { name, value = (string) templateData?.Element(VsTemplate + name) })
                                                     .Where(e => e.value != null)
                                                     .Select(e => e.name + "=" + e.value));
        }

        private static string RepositoryRoot()
        {
            var folder = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);

            while (folder != null && !File.Exists(Path.Combine(folder.FullName, "EF.Reverse.POCO.GeneratorV4.sln")))
                folder = folder.Parent;

            Assert.That(folder, Is.Not.Null,
                "Could not find EF.Reverse.POCO.GeneratorV4.sln above " + AppDomain.CurrentDomain.BaseDirectory +
                ". This test reads the checked-in VSIX project from the working tree, not from the output folder.");

            return folder.FullName;
        }
    }
}
