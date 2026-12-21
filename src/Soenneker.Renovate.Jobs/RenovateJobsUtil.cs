using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Soenneker.Extensions.HttpContent;
using Soenneker.Extensions.Task;
using Soenneker.Extensions.ValueTask;
using Soenneker.Renovate.Client.Abstract;
using Soenneker.Renovate.Jobs.Abstract;
using MediaTypeHeaderValue = System.Net.Http.Headers.MediaTypeHeaderValue;

namespace Soenneker.Renovate.Jobs;

/// <inheritdoc cref="IRenovateJobsUtil" />
public sealed class RenovateJobsUtil : IRenovateJobsUtil
{
    private readonly IRenovateClient _renovateClient;
    private readonly ILogger<RenovateJobsUtil> _logger;

    private static readonly byte[] _payload = "{\"selectedBranches\":[]}"u8.ToArray();
    private const string _mendUri = "https://developer.mend.io/api/repos/github/";

    public RenovateJobsUtil(IRenovateClient renovateClient, ILogger<RenovateJobsUtil> logger)
    {
        _renovateClient = renovateClient;
        _logger = logger;
    }

    public async ValueTask<string?> AddJob(string username, string repository, string sessionCookie, CancellationToken cancellationToken = default)
    {
        if (_logger.IsEnabled(LogLevel.Debug))
            _logger.LogDebug("Adding Renovate job ({username}/{repository})...", username, repository);

        string uri = _mendUri + Uri.EscapeDataString(username) + "/" + Uri.EscapeDataString(repository) + "/renovate/job/add";

        var content = new ByteArrayContent(_payload);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        content.Headers.Add("X-App-Id", "1");

        content.AddCookie("mend_session", sessionCookie, uri);

        using var requestMessage = new HttpRequestMessage(HttpMethod.Post, uri);
        requestMessage.Content = content;
        requestMessage.Headers.TryAddWithoutValidation("Accept", "application/json");

        HttpClient client = await _renovateClient.Get(cancellationToken).NoSync();

        try
        {
            using HttpResponseMessage response = await client.SendAsync(requestMessage, cancellationToken).NoSync();
            if (!response.IsSuccessStatusCode && !_logger.IsEnabled(LogLevel.Error))
                return null;

            string responseContent = await response.Content.ReadAsStringAsync(cancellationToken).NoSync();

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Mend returned {StatusCode} while adding Renovate job ({Username}/{Repository}): {ResponseContent}",
                    response.StatusCode, username, repository, responseContent);
                return null;
            }

            return responseContent;
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Could not add Renovate job ({Username}/{Repository})", username, repository);
            return null;
        }
    }
}
