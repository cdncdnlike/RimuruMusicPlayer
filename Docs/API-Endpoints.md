# RimuruMusicPlayer · API 地址清单

原网易云接口库共有 **155 个接口定义**，其中 **6 个**在播放器业务代码中有直接引用，共 11 个引用点。其余 149 个是接口库中的定义，不代表已在界面接入。这里只核对源码，不代表服务端仍然支持。

[纯地址列表](API-Endpoints.txt) · [结构化清单](API-Endpoints.json) · [接口定义](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs) · [请求改写](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/Utils/Request.cs#L87)

## 三乐库新增接口

网易云、QQ 音乐的请求参考 BoySirMusicPlayer（`97db10e`）；酷狗使用 cyapi.top 的歌曲接口。网易云在线搜索保留原请求。以下都是第三方 GET 接口，不代表服务商的官方 API。

| 功能 | 请求地址模板 | 代码位置 |
|---|---|---|
| 网易云 · 歌曲详情 | `https://zm.wwoyun.cn/song/detail?ids={ids}` | [OnlineTrackService.cs:155](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/OnlineTrackService.cs#L155) |
| 网易云 · 歌词和译文 | `https://zm.wwoyun.cn/lyric?id={id}` | [OnlineTrackService.cs:177](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/OnlineTrackService.cs#L177) |
| 网易云 · 歌曲文件解析（首选） | `https://api.qijieya.cn/meting/?type=url&id={id}` | [OnlineTrackService.cs:180](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/OnlineTrackService.cs#L180) |
| 网易云 · 歌曲文件解析（首选不可用时回退） | `https://api.cgpkxia.cn/?type=url&id={id}` | [OnlineTrackService.cs:14](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/OnlineTrackService.cs#L14) |
| QQ 音乐 · 歌曲搜索 | `https://cyapi.top/API/qq_music.php?apikey={key}&msg={keywords}&num=30&type=json` | [OnlineTrackService.cs:94](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/OnlineTrackService.cs#L94) |
| QQ 音乐 · 单曲详情、歌词及文件地址 | `https://cyapi.top/API/qq_music.php?apikey={key}&mid={mid}&type=json` | [OnlineTrackService.cs:299](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/OnlineTrackService.cs#L299) |
| 酷狗 · 歌曲搜索 | `https://cyapi.top/API/kugou_music.php?apikey={key}&msg={keywords}` | [OnlineTrackService.cs:66](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/OnlineTrackService.cs#L66) |
| 酷狗 · 单曲详情、歌词及文件地址 | `https://cyapi.top/API/kugou_music.php?apikey={key}&msg={keywords}&id={hash}` | [OnlineTrackService.cs:269](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/OnlineTrackService.cs#L269) |

**QQ 音乐和酷狗共用 cyapi.top 密钥**：当前版本将维护者提供的密钥编译在程序中，不读取环境变量。密钥会随源码公开，并可从程序中提取，因此应将其视为已公开。QQ 音乐和酷狗均支持歌曲搜索与单曲详情，不提供独立的专辑、歌手或歌单搜索。

`ids` 为网易云数值 ID 列表，`mid` 为 QQ 歌曲原始字符串标识。酷狗 `hash` 为搜索返回的 `id`，`keywords` 为当时的搜索关键词。两个 cyapi.top 接口的单次超时为 100 秒，切换乐库或重新搜索会取消未完成的搜索。获取详情不会请求网易云音频文件，点播时才解析媒体地址。空地址和指回解析器的重定向会被拒绝。无密钥、无权限、接口失效或音频地址为空均与搜索结果是否正常无关。

## 仍在使用的原网易云接口

以下均为 `POST`。`/search` 等短路径是 C# 接口库的内部名称，不表示本机开启了 HTTP 服务。

| 用途 | 接口名 | 请求发往 | 转发目标（如有） |
|---|---|---|---|
| 歌曲 / 专辑 / 艺术家 / 歌单搜索 | `Search` | `https://music.163.com/weapi/search/get` | — |
| 输入联想 | `SearchSuggest` | `https://music.163.com/weapi/search/suggest/web` | — |
| 专辑详情 | `Album` | `https://music.163.com/weapi/v1/album/{id}` | — |
| 歌手专辑 | `ArtistAlbum` | `https://music.163.com/weapi/artist/albums/{id}` | — |
| 歌手简介 | `ArtistDesc` | `https://music.163.com/weapi/artist/introduction` | — |
| 歌单详情 | `PlaylistDetail` | `https://music.163.com/api/linux/forward` | `https://music.163.com/api/v3/playlist/detail` |

上表是原接口库的剩余调用。原 `SongUrl`、`SongDetail` 和 `Lyric` 定义仍在仓库内，但现在的播放器不再调用它们。

## 其他网络访问

- `GET https://music.163.com`：部分歌手、专辑和歌单详情页会做[网络检查](../RimuruMusicPlayer/Helpers/NetworkHelper.cs#L13)。此地址也用于 `LoginStatus` 网页解析，另在请求头中用作 Referer。
- 动态资源：[播放地址读取](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/OnlineTrackService.cs#L183)、[音频引擎](../BassAudioEngine/bass_audio_engine.cpp#L162)、[音频与封面下载](../RimuruMusicPlayer/Helpers/DownloadHelper.cs#L128)、[封面缓存](../RimuruMusicPlayer/Models/CoverManager.cs#L363)、[图片查看](../RimuruMusicPlayer/Controls/ImageViewerWindow.xaml.cs#L74)、[封面取色](../RimuruMusicPlayer/Services/ColorExtractionService.cs#L56)。用户手动输入的链接也不是固定 API。
- 外部网页（不计入 API）：`https://github.com/LanZhan-Harmony/WindowsMusicPlayer-TheUntamedMusicPlayer` 和 `https://github.com/LanZhan-Harmony/WindowsMusicPlayer-TheUntamedMusicPlayer/issues`。不统计文档示例、XML 命名空间、构建依赖、二进制内部及临时测试目录。

## 原网易云接口库的全部定义

按内部路由排序。`●` 表示播放器业务代码有直接引用。地址按源码保留 HTTP/HTTPS、大小写及固定查询串。**发送地址**列的“同左”表示不改写；`linuxapi` 统一发往转发入口，其内部目标将路径中的 `weapi` 规范为 `api`。`web` 是单独处理的网页 GET。

`{id}`、`{uid}`、`{threadId}` 等为运行时参数。花括号中有逗号时为可选分支；`{prefix}` 按类型 0–6 依次取 `R_SO_4_`、`R_MV_5_`、`A_PL_0_`、`R_AL_3_`、`A_DJ_1_`、`R_VI_62_`、`A_EV_2_`。纯地址列表展开固定分支并去重，共 173 个发送地址模板（含新增接口），未展开用户 ID 等任意参数。

| 序号 | 功能 / 定义 | 内部路由 | 方法 / 模式 | 源码地址模板 | 发送地址 | 补充说明 |
|---:|---|---|---|---|---|---|
| 1 | 初始化昵称 · [ActivateInitProfile](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L146) | `/activate/init/profile` | POST · eapi | `http://music.163.com/eapi/activate/initProfile` | 同左 | — |
| 2 | ● 获取专辑内容 · [Album](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L157) | `/album` | POST · weapi | `https://music.163.com/weapi/v1/album/{id}` | 同左 | — |
| 3 | 专辑动态信息 · [AlbumDetailDynamic](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L168) | `/album/detail/dynamic` | POST · weapi | `https://music.163.com/api/album/detail/dynamic` | `https://music.163.com/weapi/album/detail/dynamic` | — |
| 4 | 最新专辑 · [AlbumNewest](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L179) | `/album/newest` | POST · weapi | `https://music.163.com/api/discovery/newAlbum` | `https://music.163.com/weapi/discovery/newAlbum` | — |
| 5 | 收藏/取消收藏专辑 · [AlbumSub](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L190) | `/album/sub` | POST · weapi | `https://music.163.com/api/album/{sub,unsub}` | `https://music.163.com/weapi/album/{sub,unsub}` | t 为 1 时取前者，否则取后者 |
| 6 | 已收藏专辑列表 · [AlbumSublist](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L201) | `/album/sublist` | POST · weapi | `https://music.163.com/weapi/album/sublist` | 同左 | — |
| 7 | ● 歌手专辑列表 · [ArtistAlbum](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L227) | `/artist/album` | POST · weapi | `https://music.163.com/weapi/artist/albums/{id}` | 同左 | — |
| 8 | ● 获取歌手描述 · [ArtistDesc](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L242) | `/artist/desc` | POST · weapi | `https://music.163.com/weapi/artist/introduction` | 同左 | — |
| 9 | 歌手分类列表 · [ArtistList](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L253) | `/artist/list` | POST · weapi | `https://music.163.com/weapi/artist/list` | 同左 | — |
| 10 | 获取歌手 mv · [ArtistMv](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L270) | `/artist/mv` | POST · weapi | `https://music.163.com/weapi/artist/mvs` | 同左 | — |
| 11 | 收藏/取消收藏歌手 · [ArtistSub](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L286) | `/artist/sub` | POST · weapi | `https://music.163.com/weapi/artist/{sub,unsub}` | 同左 | t 为 1 时取前者，否则取后者 |
| 12 | 收藏的歌手列表 · [ArtistSublist](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L300) | `/artist/sublist` | POST · weapi | `https://music.163.com/weapi/artist/sublist` | 同左 | — |
| 13 | 歌手热门50首歌曲 · [ArtistTopSong](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L315) | `/artist/top/song` | POST · weapi | `https://music.163.com/api/artist/top/song` | `https://music.163.com/weapi/artist/top/song` | — |
| 14 | 歌手单曲 · [Artists](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L216) | `/artists` | POST · weapi | `https://music.163.com/weapi/v1/artist/{id}` | 同左 | — |
| 15 | banner · [Banner](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L326) | `/banner` | POST · linuxapi | `https://music.163.com/api/v2/banner/get` | `https://music.163.com/api/linux/forward` | 目标：`https://music.163.com/api/v2/banner/get` |
| 16 | batch批量请求接口 · [Batch](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L343) | `/batch` | POST · eapi | `http://music.163.com/eapi/batch` | 同左 | — |
| 17 | 发送验证码 · [CaptchaSent](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L371) | `/captcha/sent` | POST · weapi | `https://music.163.com/weapi/sms/captcha/sent` | 同左 | — |
| 18 | 验证验证码 · [CaptchaVerify](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L382) | `/captcha/verify` | POST · weapi | `https://music.163.com/weapi/sms/captcha/verify` | 同左 | — |
| 19 | 检测手机号码是否已注册 · [CellphoneExistenceCheck](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L397) | `/cellphone/existence/check` | POST · eapi | `http://music.163.com/eapi/cellphone/existence/check` | 同左 | — |
| 20 | 音乐是否可用 · [CheckMusic](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L411) | `/check/music` | POST · weapi | `https://music.163.com/weapi/song/enhance/player/url` | 同左 | — |
| 21 | 发送/删除评论 · [Comment](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L425) | `/comment` | POST · weapi | `https://music.163.com/weapi/resource/comments/{add,delete,reply}` | 同左 | t 为 1 / 0 / 其他时分别对应三个分支 |
| 22 | 专辑评论 · [CommentAlbum](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L464) | `/comment/album` | POST · weapi | `https://music.163.com/weapi/v1/resource/comments/R_AL_3_{id}` | 同左 | — |
| 23 | 电台节目评论 · [CommentDj](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L480) | `/comment/dj` | POST · weapi | `https://music.163.com/weapi/v1/resource/comments/A_DJ_1_{id}` | 同左 | — |
| 24 | 获取动态评论 · [CommentEvent](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L496) | `/comment/event` | POST · weapi | `https://music.163.com/weapi/v1/resource/comments/{threadId}` | 同左 | — |
| 25 | 热门评论 · [CommentHot](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L511) | `/comment/hot` | POST · weapi | `https://music.163.com/weapi/v1/resource/hotcomments/{prefix}{id}` | 同左 | prefix 随资源类型变化，见下方说明 |
| 26 | 云村热评 · [CommentHotwallList](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L528) | `/comment/hotwall/list` | POST · weapi | `https://music.163.com/api/comment/hotwall/list/get` | `https://music.163.com/weapi/comment/hotwall/list/get` | — |
| 27 | 给评论点赞 · [CommentLike](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L539) | `/comment/like` | POST · weapi | `https://music.163.com/weapi/v1/comment/{like,unlike}` | 同左 | t 为 1 时取前者，否则取后者 |
| 28 | 歌曲评论 · [CommentMusic](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L557) | `/comment/music` | POST · weapi | `https://music.163.com/weapi/v1/resource/comments/R_SO_4_{id}` | 同左 | — |
| 29 | mv 评论 · [CommentMv](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L573) | `/comment/mv` | POST · weapi | `https://music.163.com/weapi/v1/resource/comments/R_MV_5_{id}` | 同左 | — |
| 30 | 歌单评论 · [CommentPlaylist](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L589) | `/comment/playlist` | POST · weapi | `https://music.163.com/weapi/v1/resource/comments/A_PL_0_{id}` | 同左 | — |
| 31 | 视频评论 · [CommentVideo](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L605) | `/comment/video` | POST · weapi | `https://music.163.com/weapi/v1/resource/comments/R_VI_62_{id}` | 同左 | — |
| 32 | 签到 · [DailySignin](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L621) | `/daily_signin` | POST · weapi | `https://music.163.com/weapi/point/dailyTask` | 同左 | — |
| 33 | 我的数字专辑 · [DigitalAlbumPurchased](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L632) | `/digitalAlbum/purchased` | POST · weapi | `https://music.163.com/api/digitalAlbum/purchased` | `https://music.163.com/weapi/digitalAlbum/purchased` | — |
| 34 | 电台banner · [DjBanner](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L647) | `/dj/banner` | POST · weapi | `http://music.163.com/weapi/djradio/banner/get` | 同左 | — |
| 35 | 电台 - 非热门类型 · [DjCategoryExcludehot](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L658) | `/dj/category/excludehot` | POST · weapi | `http://music.163.com/weapi/djradio/category/excludehot` | 同左 | — |
| 36 | 电台 - 推荐类型 · [DjCategoryRecommend](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L669) | `/dj/category/recommend` | POST · weapi | `http://music.163.com/weapi/djradio/home/category/recommend` | 同左 | — |
| 37 | 电台 - 分类 · [DjCatelist](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L680) | `/dj/catelist` | POST · weapi | `https://music.163.com/weapi/djradio/category/get` | 同左 | — |
| 38 | 电台 - 详情 · [DjDetail](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L691) | `/dj/detail` | POST · weapi | `https://music.163.com/weapi/djradio/get` | 同左 | — |
| 39 | 热门电台 · [DjHot](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L702) | `/dj/hot` | POST · weapi | `https://music.163.com/weapi/djradio/hot/v1` | 同左 | — |
| 40 | 电台 - 付费精选 · [DjPaygift](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L713) | `/dj/paygift` | POST · weapi | `https://music.163.com/weapi/djradio/home/paygift/list?_nmclfl=1` | 同左 | — |
| 41 | 电台 - 节目 · [DjProgram](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L724) | `/dj/program` | POST · weapi | `https://music.163.com/weapi/dj/program/byradio` | 同左 | — |
| 42 | 电台 - 节目详情 · [DjProgramDetail](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L740) | `/dj/program/detail` | POST · weapi | `https://music.163.com/weapi/dj/program/detail` | 同左 | — |
| 43 | 电台 - 节目榜 · [DjProgramToplist](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L751) | `/dj/program/toplist` | POST · weapi | `https://music.163.com/api/program/toplist/v1` | `https://music.163.com/weapi/program/toplist/v1` | — |
| 44 | 电台 - 24小时节目榜 · [DjProgramToplistHours](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L762) | `/dj/program/toplist/hours` | POST · weapi | `https://music.163.com/api/program/toplist/hours` | `https://music.163.com/weapi/program/toplist/hours` | — |
| 45 | 电台 - 类别热门电台 · [DjRadioHot](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L773) | `/dj/radio/hot` | POST · weapi | `https://music.163.com/api/djradio/hot` | `https://music.163.com/weapi/djradio/hot` | — |
| 46 | 电台 - 推荐 · [DjRecommend](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L788) | `/dj/recommend` | POST · weapi | `https://music.163.com/weapi/djradio/recommend/v1` | 同左 | — |
| 47 | 电台 - 分类推荐 · [DjRecommendType](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L799) | `/dj/recommend/type` | POST · weapi | `https://music.163.com/weapi/djradio/recommend` | 同左 | — |
| 48 | 电台 - 订阅 · [DjSub](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L810) | `/dj/sub` | POST · weapi | `https://music.163.com/weapi/djradio/{sub,unsub}` | 同左 | t 为 1 时取前者，否则取后者 |
| 49 | 电台的订阅列表 · [DjSublist](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L821) | `/dj/sublist` | POST · weapi | `https://music.163.com/weapi/djradio/get/subed` | 同左 | — |
| 50 | 电台 - 今日优选 · [DjTodayPerfered](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L836) | `/dj/today/perfered` | POST · weapi | `http://music.163.com/weapi/djradio/home/today/perfered` | 同左 | — |
| 51 | 电台 - 新晋电台榜/热门电台榜 · [DjToplist](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L847) | `/dj/toplist` | POST · weapi | `https://music.163.com/api/djradio/toplist` | `https://music.163.com/weapi/djradio/toplist` | — |
| 52 | 电台 - 24小时主播榜 · [DjToplistHours](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L862) | `/dj/toplist/hours` | POST · weapi | `https://music.163.com/api/dj/toplist/hours` | `https://music.163.com/weapi/dj/toplist/hours` | — |
| 53 | 电台 - 主播新人榜 · [DjToplistNewcomer](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L873) | `/dj/toplist/newcomer` | POST · weapi | `https://music.163.com/api/dj/toplist/newcomer` | `https://music.163.com/weapi/dj/toplist/newcomer` | — |
| 54 | 电台 - 付费精品 · [DjToplistPay](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L884) | `/dj/toplist/pay` | POST · weapi | `https://music.163.com/api/djradio/toplist/pay` | `https://music.163.com/weapi/djradio/toplist/pay` | — |
| 55 | 电台 - 最热主播榜 · [DjToplistPopular](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L895) | `/dj/toplist/popular` | POST · weapi | `https://music.163.com/api/dj/toplist/popular` | `https://music.163.com/weapi/dj/toplist/popular` | — |
| 56 | 获取动态消息 · [Event](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L906) | `/event` | POST · weapi | `https://music.163.com/weapi/v1/event/get` | 同左 | — |
| 57 | 删除用户动态 · [EventDel](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L920) | `/event/del` | POST · weapi | `https://music.163.com/eapi/event/delete` | `https://music.163.com/weapi/event/delete` | — |
| 58 | 转发用户动态 · [EventForward](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L931) | `/event/forward` | POST · weapi | `https://music.163.com/weapi/event/forward` | 同左 | — |
| 59 | 垃圾桶 · [FmTrash](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L946) | `/fm_trash` | POST · weapi | `https://music.163.com/weapi/radio/trash/add?alg=RT&songId={id}&time={time}` | 同左 | time 默认 25 |
| 60 | 关注/取消关注用户 · [Follow](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L958) | `/follow` | POST · weapi | `https://music.163.com/weapi/user/{follow,delfollow}/{id}` | 同左 | t 为 1 时取前者，否则取后者 |
| 61 | 获取热门话题 · [HotTopic](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L970) | `/hot/topic` | POST · weapi | `http://music.163.com/weapi/act/hot` | 同左 | — |
| 62 | 喜欢音乐 · [Like](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L981) | `/like` | POST · weapi | `https://music.163.com/weapi/radio/like?alg={alg}&trackId={id}&time={time}` | 同左 | alg 默认 itembased；time 默认 25 |
| 63 | 喜欢音乐列表 · [Likelist](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L993) | `/likelist` | POST · weapi | `https://music.163.com/weapi/song/like/get` | 同左 | — |
| 64 | 邮箱登录 · [Login](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1004) | `/login` | POST · weapi | `https://music.163.com/weapi/login` | 同左 | — |
| 65 | 手机登录 · [LoginCellphone](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1022) | `/login/cellphone` | POST · weapi | `https://music.163.com/weapi/login/cellphone` | 同左 | — |
| 66 | 登录刷新 · [LoginRefresh](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1041) | `/login/refresh` | POST · weapi | `https://music.163.com/weapi/login/token/refresh` | 同左 | — |
| 67 | 登录状态 · [LoginStatus](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1052) | `/login/status` | GET · web | `https://music.163.com` | 同左 | 网页解析，不是 JSON 接口 · [实现](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiService.cs#L168) |
| 68 | 退出登录 · [Logout](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1057) | `/logout` | POST · weapi | `https://music.163.com/weapi/logout` | 同左 | — |
| 69 | 歌词 · [Lyric](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1068) | `/lyric` | POST · linuxapi | `https://music.163.com/weapi/song/lyric?lv=-1&kv=-1&tv=-1` | `https://music.163.com/api/linux/forward` | 目标：`https://music.163.com/api/song/lyric?lv=-1&kv=-1&tv=-1` |
| 70 | 通知 - 评论 · [MsgComments](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1079) | `/msg/comments` | POST · weapi | `https://music.163.com/api/v1/user/comments/{uid}` | `https://music.163.com/weapi/v1/user/comments/{uid}` | — |
| 71 | 通知 - @我 · [MsgForwards](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1095) | `/msg/forwards` | POST · weapi | `https://music.163.com/api/forwards/get` | `https://music.163.com/weapi/forwards/get` | — |
| 72 | 通知 - 通知 · [MsgNotices](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1110) | `/msg/notices` | POST · weapi | `https://music.163.com/api/msg/notices` | `https://music.163.com/weapi/msg/notices` | — |
| 73 | 通知 - 私信 · [MsgPrivate](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1125) | `/msg/private` | POST · weapi | `https://music.163.com/api/msg/private/users` | `https://music.163.com/weapi/msg/private/users` | — |
| 74 | 私信内容 · [MsgPrivateHistory](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1140) | `/msg/private/history` | POST · weapi | `https://music.163.com/api/msg/private/history` | `https://music.163.com/weapi/msg/private/history` | — |
| 75 | 全部 mv · [MvAll](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1156) | `/mv/all` | POST · weapi | `https://interface.music.163.com/api/mv/all` | `https://interface.music.163.com/weapi/mv/all` | — |
| 76 | 获取 mv 数据 · [MvDetail](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1183) | `/mv/detail` | POST · weapi | `https://music.163.com/weapi/mv/detail` | 同左 | — |
| 77 | 网易出品mv · [MvExclusiveRcmd](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1194) | `/mv/exclusive/rcmd` | POST · weapi | `https://interface.music.163.com/api/mv/exclusive/rcmd` | `https://interface.music.163.com/weapi/mv/exclusive/rcmd` | — |
| 78 | 最新 mv · [MvFirst](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1205) | `/mv/first` | POST · weapi | `https://interface.music.163.com/weapi/mv/first` | 同左 | — |
| 79 | 收藏/取消收藏 MV · [MvSub](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1220) | `/mv/sub` | POST · weapi | `https://music.163.com/weapi/mv/{sub,unsub}` | 同左 | t 为 1 时取前者，否则取后者 |
| 80 | 收藏的 MV 列表 · [MvSublist](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1234) | `/mv/sublist` | POST · weapi | `https://music.163.com/weapi/cloudvideo/allvideo/sublist` | 同左 | — |
| 81 | mv 地址 · [MvUrl](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1249) | `/mv/url` | POST · weapi | `https://music.163.com/weapi/song/enhance/play/mv/url` | 同左 | — |
| 82 | 私人 FM · [PersonalFm](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1319) | `/personal_fm` | POST · weapi | `https://music.163.com/weapi/v1/radio/get` | 同左 | — |
| 83 | 推荐歌单 · [Personalized](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1260) | `/personalized` | POST · weapi | `https://music.163.com/weapi/personalized/playlist` | 同左 | — |
| 84 | 推荐电台 · [PersonalizedDjprogram](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1275) | `/personalized/djprogram` | POST · weapi | `https://music.163.com/weapi/personalized/djprogram` | 同左 | — |
| 85 | 推荐 mv · [PersonalizedMv](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1286) | `/personalized/mv` | POST · weapi | `https://music.163.com/weapi/personalized/mv` | 同左 | — |
| 86 | 推荐新音乐 · [PersonalizedNewsong](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1297) | `/personalized/newsong` | POST · weapi | `https://music.163.com/weapi/personalized/newsong` | 同左 | — |
| 87 | 独家放送 · [PersonalizedPrivatecontent](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1308) | `/personalized/privatecontent` | POST · weapi | `https://music.163.com/weapi/personalized/privatecontent` | 同左 | — |
| 88 | 歌单分类 · [PlaylistCatlist](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1330) | `/playlist/catlist` | POST · weapi | `https://music.163.com/weapi/playlist/catalogue` | 同左 | — |
| 89 | 新建歌单 · [PlaylistCreate](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1341) | `/playlist/create` | POST · weapi | `https://music.163.com/weapi/playlist/create` | 同左 | — |
| 90 | 删除歌单 · [PlaylistDelete](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1352) | `/playlist/delete` | POST · weapi | `https://music.163.com/weapi/playlist/delete` | 同左 | — |
| 91 | 更新歌单描述 · [PlaylistDescUpdate](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1363) | `/playlist/desc/update` | POST · eapi | `http://interface3.music.163.com/eapi/playlist/desc/update` | 同左 | — |
| 92 | ● 获取歌单详情 · [PlaylistDetail](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1374) | `/playlist/detail` | POST · linuxapi | `https://music.163.com/weapi/v3/playlist/detail` | `https://music.163.com/api/linux/forward` | 目标：`https://music.163.com/api/v3/playlist/detail` |
| 93 | 热门歌单分类 · [PlaylistHot](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1389) | `/playlist/hot` | POST · weapi | `https://music.163.com/weapi/playlist/hottags` | 同左 | — |
| 94 | 更新歌单名 · [PlaylistNameUpdate](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1400) | `/playlist/name/update` | POST · eapi | `http://interface3.music.163.com/eapi/playlist/update/name` | 同左 | — |
| 95 | 收藏/取消收藏歌单 · [PlaylistSubscribe](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1411) | `/playlist/subscribe` | POST · weapi | `https://music.163.com/weapi/playlist/{subscribe,unsubscribe}` | 同左 | t 为 1 时取前者，否则取后者 |
| 96 | 歌单收藏者 · [PlaylistSubscribers](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1423) | `/playlist/subscribers` | POST · weapi | `https://music.163.com/weapi/playlist/subscribers` | 同左 | — |
| 97 | 更新歌单标签 · [PlaylistTagsUpdate](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1438) | `/playlist/tags/update` | POST · eapi | `http://interface3.music.163.com/eapi/playlist/tags/update` | 同左 | — |
| 98 | 对歌单添加或删除歌曲 · [PlaylistTracks](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1449) | `/playlist/tracks` | POST · weapi | `https://music.163.com/weapi/playlist/manipulate/tracks` | 同左 | — |
| 99 | 更新歌单 · [PlaylistUpdate](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1460) | `/playlist/update` | POST · weapi | `https://music.163.com/weapi/batch` | 同左 | — |
| 100 | 心动模式/智能播放 · [PlaymodeIntelligenceList](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1488) | `/playmode/intelligence/list` | POST · weapi | `http://music.163.com/weapi/playmode/intelligence/list` | 同左 | — |
| 101 | 推荐节目 · [ProgramRecommend](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1508) | `/program/recommend` | POST · weapi | `https://music.163.com/weapi/program/recommend/v1` | 同左 | — |
| 102 | 更换绑定手机 · [Rebind](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1523) | `/rebind` | POST · weapi | `https://music.163.com/api/user/replaceCellphone` | `https://music.163.com/weapi/user/replaceCellphone` | — |
| 103 | 每日推荐歌单 · [RecommendResource](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1539) | `/recommend/resource` | POST · weapi | `https://music.163.com/weapi/v1/discovery/recommend/resource` | 同左 | — |
| 104 | 每日推荐歌曲 · [RecommendSongs](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1550) | `/recommend/songs` | POST · weapi | `https://music.163.com/weapi/v1/discovery/recommend/songs` | 同左 | — |
| 105 | 注册(修改密码) · [RegisterCellphone](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1561) | `/register/cellphone` | POST · weapi | `https://music.163.com/weapi/register/cellphone` | 同左 | — |
| 106 | 相关视频 · [RelatedAllvideo](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1580) | `/related/allvideo` | POST · weapi | `https://music.163.com/weapi/cloudvideo/v1/allvideo/rcmd` | 同左 | — |
| 107 | 相关歌单推荐 · [RelatedPlaylist](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1598) | `/related/playlist` | GET · web | `https://music.163.com/playlist?id={id}` | 同左 | 网页解析，不是 JSON 接口 · [实现](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiService.cs#L218) |
| 108 | 资源点赞( MV,电台,视频) · [ResourceLike](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1603) | `/resource/like` | POST · weapi | `https://music.163.com/weapi/resource/{like,unlike}` | 同左 | t 为 1 时取前者，否则取后者 |
| 109 | 听歌打卡 · [Scrobble](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1620) | `/scrobble` | POST · weapi | `https://music.163.com/weapi/feedback/weblog` | 同左 | — |
| 110 | ● 搜索 · [Search](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1657) | `/search` | POST · weapi | `https://music.163.com/weapi/search/get` | 同左 | — |
| 111 | 默认搜索关键词 · [SearchDefault](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1673) | `/search/default` | POST · eapi | `http://interface3.music.163.com/eapi/search/defaultkeyword/get` | 同左 | — |
| 112 | 热搜列表(简略) · [SearchHot](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1684) | `/search/hot` | POST · weapi | `https://music.163.com/weapi/search/hot` | 同左 | — |
| 113 | 热搜列表(详细) · [SearchHotDetail](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1695) | `/search/hot/detail` | POST · weapi | `https://music.163.com/weapi/hotsearchlist/get` | 同左 | — |
| 114 | 搜索多重匹配 · [SearchMultimatch](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1706) | `/search/multimatch` | POST · weapi | `https://music.163.com/weapi/search/suggest/multimatch` | 同左 | — |
| 115 | ● 搜索建议 · [SearchSuggest](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1717) | `/search/suggest` | POST · weapi | `https://music.163.com/weapi/search/suggest/{web,keyword}` | 同左 | 播放器使用 web；type 为 mobile 时使用 keyword |
| 116 | 发送私信(带歌单) · [SendPlaylist](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1729) | `/send/playlist` | POST · weapi | `https://music.163.com/weapi/msg/private/send` | 同左 | — |
| 117 | 发送私信 · [SendText](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1745) | `/send/text` | POST · weapi | `https://music.163.com/weapi/msg/private/send` | 同左 | — |
| 118 | 设置 · [Setting](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1761) | `/setting` | POST · weapi | `https://music.163.com/api/user/setting` | `https://music.163.com/weapi/user/setting` | — |
| 119 | 分享歌曲、歌单、mv、电台、电台节目到动态 · [ShareResource](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1772) | `/share/resource` | POST · weapi | `http://music.163.com/weapi/share/friends/resource` | 同左 | — |
| 120 | 获取相似歌手 · [SimiArtist](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1787) | `/simi/artist` | POST · weapi | `https://music.163.com/weapi/discovery/simiArtist` | 同左 | — |
| 121 | 相似 mv · [SimiMv](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1798) | `/simi/mv` | POST · weapi | `https://music.163.com/weapi/discovery/simiMV` | 同左 | — |
| 122 | 获取相似歌单 · [SimiPlaylist](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1809) | `/simi/playlist` | POST · weapi | `https://music.163.com/weapi/discovery/simiPlaylist` | 同左 | — |
| 123 | 获取相似音乐 · [SimiSong](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1824) | `/simi/song` | POST · weapi | `https://music.163.com/weapi/v1/discovery/simiSong` | 同左 | — |
| 124 | 获取最近 5 个听了这首歌的用户 · [SimiUser](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1839) | `/simi/user` | POST · weapi | `https://music.163.com/weapi/discovery/simiUser` | 同左 | — |
| 125 | 获取歌曲详情 · [SongDetail](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1854) | `/song/detail` | POST · weapi | `https://music.163.com/weapi/v3/song/detail` | 同左 | — |
| 126 | 获取音乐 url · [SongUrl](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1875) | `/song/url` | POST · linuxapi | `https://music.163.com/api/song/enhance/player/url` | `https://music.163.com/api/linux/forward` | 目标：`https://music.163.com/api/song/enhance/player/url` |
| 127 | 新碟上架 · [TopAlbum](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1933) | `/top/album` | POST · weapi | `https://music.163.com/weapi/album/new` | 同左 | — |
| 128 | 热门歌手 · [TopArtists](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1949) | `/top/artists` | POST · weapi | `https://music.163.com/weapi/artist/top` | 同左 | — |
| 129 | 排行榜 · [Top_List](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1964) | `/top/list` | POST · linuxapi | `https://music.163.com/weapi/v3/playlist/detail` | `https://music.163.com/api/linux/forward` | 目标：`https://music.163.com/api/v3/playlist/detail` |
| 130 | mv 排行 · [TopMv](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1978) | `/top/mv` | POST · weapi | `https://music.163.com/weapi/mv/toplist` | 同左 | — |
| 131 | 歌单 ( 网友精选碟 ) · [TopPlaylist](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1994) | `/top/playlist` | POST · weapi | `https://music.163.com/weapi/playlist/list` | 同左 | — |
| 132 | 获取精品歌单 · [TopPlaylistHighquality](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L2011) | `/top/playlist/highquality` | POST · weapi | `https://music.163.com/weapi/playlist/highquality/list` | 同左 | — |
| 133 | 新歌速递 · [TopSong](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L2027) | `/top/song` | POST · weapi | `https://music.163.com/weapi/v1/discovery/new/songs` | 同左 | — |
| 134 | 所有榜单 · [Toplist](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1895) | `/toplist` | POST · linuxapi | `https://music.163.com/weapi/toplist` | `https://music.163.com/api/linux/forward` | 目标：`https://music.163.com/api/toplist` |
| 135 | 歌手榜 · [ToplistArtist](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1906) | `/toplist/artist` | POST · weapi | `https://music.163.com/weapi/toplist/artist` | 同左 | — |
| 136 | 所有榜单内容摘要 · [ToplistDetail](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L1922) | `/toplist/detail` | POST · weapi | `https://music.163.com/weapi/toplist/detail` | 同左 | — |
| 137 | 用户电台 · [UserAudio](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L2038) | `/user/audio` | POST · weapi | `https://music.163.com/weapi/djradio/get/byuser` | 同左 | — |
| 138 | 云盘 · [UserCloud](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L2049) | `/user/cloud` | POST · weapi | `https://music.163.com/weapi/v1/cloud/get` | 同左 | — |
| 139 | 云盘歌曲删除 · [UserCloudDel](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L2060) | `/user/cloud/del` | POST · weapi | `http://music.163.com/weapi/cloud/del` | 同左 | — |
| 140 | 云盘数据详情 · [UserCloudDetail](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L2071) | `/user/cloud/detail` | POST · weapi | `https://music.163.com/weapi/v1/cloud/get/byids` | 同左 | — |
| 141 | 获取用户详情 · [UserDetail](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L2082) | `/user/detail` | POST · weapi | `https://music.163.com/weapi/v1/user/detail/{uid}` | 同左 | — |
| 142 | 获取用户电台 · [UserDj](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L2093) | `/user/dj` | POST · weapi | `https://music.163.com/weapi/dj/program/{uid}` | 同左 | — |
| 143 | 获取用户动态 · [UserEvent](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L2104) | `/user/event` | POST · weapi | `https://music.163.com/weapi/event/get/{uid}` | 同左 | — |
| 144 | 获取用户粉丝列表 · [UserFolloweds](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L2120) | `/user/followeds` | POST · eapi | `https://music.163.com/eapi/user/getfolloweds/{uid}` | 同左 | — |
| 145 | 获取用户关注列表 · [UserFollows](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L2135) | `/user/follows` | POST · weapi | `https://music.163.com/weapi/user/getfollows/{uid}` | 同左 | — |
| 146 | 获取用户歌单 · [UserPlaylist](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L2150) | `/user/playlist` | POST · weapi | `https://music.163.com/weapi/user/playlist` | 同左 | — |
| 147 | 获取用户播放记录 · [UserRecord](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L2165) | `/user/record` | POST · weapi | `https://music.163.com/weapi/v1/play/record` | 同左 | — |
| 148 | 获取用户信息 , 歌单，收藏，mv, dj 数量 · [UserSubcount](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L2176) | `/user/subcount` | POST · weapi | `https://music.163.com/weapi/subcount` | 同左 | — |
| 149 | 更新用户信息 · [UserUpdate](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L2187) | `/user/update` | POST · weapi | `https://music.163.com/weapi/user/profile/update` | 同左 | — |
| 150 | 视频详情 · [VideoDetail](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L2206) | `/video/detail` | POST · weapi | `https://music.163.com/weapi/cloudvideo/v1/video/detail` | 同左 | — |
| 151 | 获取视频标签下的视频 · [VideoGroup](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L2217) | `/video/group` | POST · weapi | `https://music.163.com/weapi/videotimeline/videogroup/get` | 同左 | — |
| 152 | 获取视频标签列表 · [VideoGroupList](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L2233) | `/video/group/list` | POST · weapi | `https://music.163.com/api/cloudvideo/group/list` | `https://music.163.com/weapi/cloudvideo/group/list` | — |
| 153 | 收藏视频 · [VideoSub](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L2244) | `/video/sub` | POST · weapi | `https://music.163.com/weapi/cloudvideo/video/{sub,unsub}` | 同左 | t 为 1 时取前者，否则取后者 |
| 154 | 获取视频播放地址 · [VideoUrl](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L2255) | `/video/url` | POST · weapi | `https://music.163.com/weapi/cloudvideo/playurl` | 同左 | — |
| 155 | 操作记录 （无文档） · [Weblog](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/CloudMusicApiProvider.cs#L2269) | `/weblog` | POST · weapi | `https://music.163.com/weapi/feedback/weblog` | 同左 | — |

## 业务代码引用位置

- `Search`：[CloudAlbumSearchHelper.cs:94](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/Helpers/CloudAlbumSearchHelper.cs#L94)、[CloudArtistSearchHelper.cs:95](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/Helpers/CloudArtistSearchHelper.cs#L95)、[CloudPlaylistSearchHelper.cs:95](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/Helpers/CloudPlaylistSearchHelper.cs#L95)、[CloudSongSearchHelper.cs:28](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/Helpers/CloudSongSearchHelper.cs#L28)
- `SearchSuggest`：[CloudSuggestSearchHelper.cs:23](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/Helpers/CloudSuggestSearchHelper.cs#L23)
- `Album`：[CloudOnlineAlbumInfo.cs:137](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/Models/CloudOnlineAlbumInfo.cs#L137)、[CloudOnlineAlbumInfo.cs:241](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/Models/CloudOnlineAlbumInfo.cs#L241)
- `ArtistAlbum`：[CloudArtistDetailSearchHelper.cs:117](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/Helpers/CloudArtistDetailSearchHelper.cs#L117)、[CloudOnlineArtistInfo.cs:57](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/Models/CloudOnlineArtistInfo.cs#L57)
- `ArtistDesc`：[CloudArtistDetailSearchHelper.cs:32](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/Helpers/CloudArtistDetailSearchHelper.cs#L32)
- `PlaylistDetail`：[CloudOnlinePlaylistInfo.cs:96](../RimuruMusicPlayer/OnlineAPIs/CloudMusicAPI/Models/CloudOnlinePlaylistInfo.cs#L96)
