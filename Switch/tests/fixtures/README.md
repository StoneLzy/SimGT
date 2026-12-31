# 驾校后期实机抽查的临时档

`academy99.bin` 是 Mac 以原 240 Hz 教练控制和真实逐课原版结算完成索引 0–98 后，导出的 *测试* 记录，不是玩家记录。索引 99（MS · 10）未跑、未授证。首次真机跑全长北环需约 6 分半，不应为了造一个初始档而在主机重复跑 99 课。

复现：编译 Mac 版；在之前不存在的目录上以 `NX_SCHOOL_TEST=fixture NX_DRIVER_DIR=/path/new-book dotnet .work/nx/mac/SimGTNX.dll` 运行；将 `new-book/academy99.bin` 与这里逐字节比较。每次实际准备从零跑 99 课；不编辑奖牌或余额字段。`sg-mastery` 在 native 已确认的临时目录中导入，正常游戏不会载入。验收只对随后实际跑的课程作出真机判断。
