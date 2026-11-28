using System.Net;
using System.Text;
using Listenarr.Tests.Common;

namespace Listenarr.Tests.Mocks.Indexers
{
    public class IndexerHttpApiMock : BaseApiMock
    {
        public void RespondJson(string pattern, string json, HttpStatusCode status = HttpStatusCode.OK)
        {
            AddRoute(
                pattern,
                (_, _) => Task.FromResult(new HttpResponseMessage(status)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                }));
        }

        public void Redirect(string pattern, string location)
        {
            AddRoute(
                pattern,
                (_, _) =>
                {
                    var response = new HttpResponseMessage(HttpStatusCode.Found);
                    response.Headers.Location = new Uri(location, UriKind.RelativeOrAbsolute);
                    return Task.FromResult(response);
                });
        }
    }
}
