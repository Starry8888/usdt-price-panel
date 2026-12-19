# 行情窗 · USDT Price Panel

Windows 桌面置顶行情窗，使用币安公开接口，无需账户或 API 密钥。仅展示行情，不提供交易功能。

## 编译与运行

Windows 10/11（64 位），需 .NET Framework 4.8。双击 build.cmd 编译，再运行同目录的 PricePanel.exe。

## 使用

- 默认显示 BTC、ETH，左列为 USDT 现货，右列为 USDT 永续合约最新成交价。
- 右键选择币种，搜索并勾选，按勾选顺序排列。选择保存在本机 %LOCALAPPDATA% 下的 USDTPanel-coins.txt。
- 拖动调整位置。币种过多时用滚轮翻看。右键可切换背景、市场、置顶和刷新间隔。
- 单击系统托盘绿色折线图标隐藏或显示窗口，右键可退出。
- 默认每 5 秒刷新。绿色和红色表示相对上次报价上涨和下跌。缺少对应市场、断线或报价过期时显示横线。

程序直连 api.binance.com 和 fapi.binance.com，网络可用性取决于所在地区与网络环境。
