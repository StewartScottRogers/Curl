using Curl.Api.EngineContracts.Multi;
using Libcurl.Easy;

namespace Libcurl.Multi;

/// <summary>
/// <c>CURLMOPT_NOTIFYFUNCTION</c>'s <c>curl_notify_callback</c>: told of a notification <c>curl_multi_notify_enable</c> switched on.
/// <c>CURLMOPT_NOTIFYDATA</c> (<c>user_data</c>) is the delegate's closure.
/// </summary>
/// <param name="multi"><c>multi</c>: the multi handle that sends the notification.</param>
/// <param name="notification"><c>notification</c>: what happened.</param>
/// <param name="easy">
/// <c>easy</c>: the handle it happened to. For <see cref="CurlMultiNotification.EasyDone"/> that is the application's easy handle; for
/// <see cref="CurlMultiNotification.InfoRead"/> it is the multi handle's own internal handle (<see cref="CurlEasy.IsInternal"/>), as
/// libcurl 8.23.0 hands its <c>admin</c> handle, which the application cannot add, remove, configure or clean up.
/// </param>
public delegate void CurlMultiNotifyCallback(CurlMulti multi, CurlMultiNotification notification, CurlEasy easy);
