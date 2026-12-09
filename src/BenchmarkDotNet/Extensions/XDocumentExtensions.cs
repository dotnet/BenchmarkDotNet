#if NETSTANDARD2_0
using System.Xml.Linq;

namespace BenchmarkDotNet.Extensions;

internal static class XDocumentExtensions
{
    extension(XDocument)
    {
        /// <summary>
        /// Helper extension method for netstandard2.0.
        /// It provides an API `LoadAsync`, but the actual processing is performed synchronously.
        /// </summary>
        public static async ValueTask<XDocument> LoadAsync(Stream stream, LoadOptions loadOptions, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return XDocument.Load(stream, loadOptions);
        }
    }

    extension(XDocument doc)
    {
        /// <summary>
        /// Helper extension method for netstandard2.0.
        /// It provides an API `SaveAsync`, but the actual processing is performed synchronously.
        /// </summary>
        public async ValueTask SaveAsync(Stream stream, SaveOptions options, CancellationToken cancellationToken)
        {
            doc.Save(stream, options);
        }
    }
}
#endif
