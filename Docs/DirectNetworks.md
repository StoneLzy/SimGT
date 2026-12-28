# 用 Tailscale 异地联机

双方使用相同版本的 SimGT 联机版，在各自的电脑上连接 Tailscale。若双方已有彼此可达的设备，直接跳到开房步骤。无需在游戏里输入账号、密码或密钥，也无需把端口开放到公网。

## 只共享房主电脑

1. 房主打开 Tailscale 的 [Machines 设备页](https://console.tailscale.com/admin/machines)，找到运行游戏的电脑，在该行的「…」中选择 **Share**。
2. 为每位可信好友分别发送一次性邀请。邀请链接请私发，收到链接的人可能获得访问权限。保持出口节点共享关闭。
3. 好友以自己的账号接受邀请。有些受管网络需要由所有者、管理员或 IT 管理员接受。接受前可查看 [Tailscale 的共享规则](https://tailscale.com/docs/features/sharing)。

好友只能通过这次邀请访问获分享的设备，房主的其余设备不会随之共享。**设备共享的范围可能超过游戏本身**，实际可访问哪些服务取决于网络访问策略和本机防火墙。接受邀请会向共享方提供收件人的邮箱、头像和建立连接所需的网络信息。[共享范围和访问控制](https://tailscale.com/docs/features/sharing)

## 开房与加入

1. 房主在联机大厅选择 Tailscale 直连，创建房间。将候选地址与 Tailscale 客户端显示的本机 IPv4 逐字核对，再将正确的地址私发给好友。网络变化后可刷新候选列表。
2. 好友在直连界面粘贴**房主的 IPv4**，只填四段数字，点击「加入房间」。房主看到车手到齐后开始比赛。
3. 比赛结束后，若无需继续共享，房主可在该电脑的 **Share** 面板撤销邀请或访问权限。退出游戏不会自动撤销设备共享。[撤销共享](https://tailscale.com/docs/features/sharing)

游戏只列举本机已连接网卡。候选使用的 `100.64.0.0/10` 地址段也可能由运营商使用，出现候选无法证明 Tailscale 已登录或对方可达。[Tailscale 地址说明](https://tailscale.com/docs/concepts/tailscale-ip-addresses)

若无法加入，先确认双方的 Tailscale 已连接、邀请已接受、地址属于房主正在运行游戏的设备。再确认双方网络策略和本机防火墙允许好友通过 Tailscale 访问房主的 UDP 29640。不要关闭防火墙或配置公网端口转发。
