using System.Net;
using System.Text.RegularExpressions;
using Yarp.ReverseProxy.Configuration;
using Yarp.ReverseProxy.Forwarder;

namespace Vairas.Gateway.Configuration.Options;


public sealed class GatewayOptions
{
    public string Issuer { get; set; } = "";
    public string MetadataAddress { get; set; } = "";
    public string[] BrowserOrigins { get; set; } = [];
    public string[] TrustedProxies { get; set; } = [];
    public string[] ForwardedHosts { get; set; } = [];
    /// <summary>
    /// Addresses of the platform's own workloads that call business APIs through the Gateway on behalf of many users
    /// (Chat Backend, MCP Server). They are not counted against the per-address limit, which would otherwise make all
    /// assistant users share one quota; every such request is still limited per authenticated user.
    /// </summary>
    public string[] WorkloadAddresses { get; set; } = [];
    public int ApiTimeoutSeconds { get; set; } = 30;
    public int FileTimeoutSeconds { get; set; } = 120;
    public int IpRequestsPerMinute { get; set; } = 300;
    public int AuthenticationRequestsPerMinute { get; set; } = 20;
    public int UserRequestsPerMinute { get; set; } = 120;
    public Dictionary<string, ServiceDestination> Services { get; set; } = [];
}
