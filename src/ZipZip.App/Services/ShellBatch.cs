// 版权所有 © 2026 优雅草科技
// 作者：卓伊凡
// 抖音号：zhuoivan
// 微信号：yikeyouyacao
// 邮箱：422108995@qq.com
using ZipZip.Core;

namespace ZipZip.App.Services;

internal static class ShellBatch
{
    public static Task<IReadOnlyList<string>?> CollectAsync(string verb, IReadOnlyList<string> paths) =>
        PathBurst.SubmitAsync(verb, paths);
}
