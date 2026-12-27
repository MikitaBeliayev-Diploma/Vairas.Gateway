extern alias DocumentsApi;
extern alias GatewayApi;
extern alias SchoolTests;
extern alias UserApi;
// The applications started side by side are referenced under aliases: each of them has an entry point named Program,
// and several declare types with the same names.

global using DocumentsApi::Vairas.DocumentManagement.Controllers.Common.Requests;
global using DocumentsApi::Vairas.DocumentManagement.Controllers.DocumentGeneration.Requests;
global using DocumentsApi::Vairas.DocumentManagement.Controllers.DocumentTemplates.Requests;
global using DocumentsApi::Vairas.DocumentManagement.Rendering;
global using DocumentKind = Vairas.DocumentManagement.Domain.Entities.DocumentKind;
global using DocumentsProgram = DocumentsApi::Program;
global using EnvironmentFixture = SchoolTests::Vairas.SchoolManagement.Tests.Infrastructure.IntegrationEnvironment;
global using GatewayApplication = GatewayApi::Vairas.Gateway.GatewayApplication;
global using GatewayServices = GatewayApi::Vairas.Gateway.Constants.IntegrationConstants;
global using ScanStatus = Vairas.DocumentManagement.Domain.Entities.ScanStatus;
global using UserJwt = UserApi::Vairas.UserManagement.Configuration.Options.JwtOptions;
