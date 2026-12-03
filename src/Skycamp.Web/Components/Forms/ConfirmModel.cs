using Skycamp.Web.Api;

namespace Skycamp.Web.Components.Forms;

public sealed record ConfirmModel(string Title, string Message, string ConfirmText, Func<CancellationToken, Task<ApiResult>> Action);
