# CakePet 1.30 素材包与玩法方案

## 玩家入口

在「创建角色」选择预装、已有素材包或单个素材包 ZIP，再选择玩法方案。预装骨骼模板默认使用「自然生活」。随时可以从「角色设置」或桌宠右键菜单切换，同一素材包下的其他角色不受影响。同一角色召唤出的多个实例共用该角色的方案。

切回原方案会恢复之前的参数。「恢复方案预设」只重置当前方案管理的项目。全局开关继续生效。

## 从空白开始

1. 在「新建素材包」选「空白素材包」。添加图片帧并创建动画，至少有一个可播放动作才能召唤。
2. 在「功能 → 玩法方案与设置页」建一个开关参数和一个设置页，将开关放入该页，确认。
3. 新建功能，选择「玩家交互 → 按下并松开」，同时要求该方案参数开启。行为选播放刚创建的动画。
4. 将此功能加入新模块，创建两个方案，只在其中一个方案中勾选模块。设置页也可关联该模块，这样另一个方案中会自动隐藏这页。
5. 保存素材包，创建角色，依次验证切换方案、修改参数和重新打开角色。要用同一开关控制多个动作，可在多个功能条件中引用它。

## 数据契约

在 `modes.jsonc` 顶层写入 `"version": "1.30"`。下例为可选的 `behavior` 对象，假定 `functions` 中已有名为 `wave` 的功能 ID。

```json
{
  "default": "normal",
  "modules": {
    "welcome": { "name": "挥手", "functions": ["wave"] }
  },
  "parameters": {
    "chance": { "name": "挥手概率", "type": "number", "min": 0, "max": 1, "default": 0.4 }
  },
  "pages": [
    { "name": "问候", "keys": ["chance"], "modules": ["welcome"] }
  ],
  "profiles": {
    "normal": { "name": "日常", "modules": ["welcome"], "values": { "chance": 0.7 } },
    "quiet": { "name": "安静", "modules": [], "settings": { "moveEnabled": false }, "hide": ["motion"] }
  }
}
```

- 模块按功能 ID 关联。多个已选模块取并集，同一功能只参与一次选择。未分配的功能保持原有条件、分组开关和条件组合规则。空模块列表关闭所有受管理的功能，省略列表则不筛选。
- 参数支持 boolean、number、string，字符串可提供 options。在条件或行为中可用 `[self.params.chance]`，或为功能设置 `"probability": "[self.params.chance]"`。概率值为 0 到 1。
- 设置页按 keys 排列控件。指定 modules 后，至少一个所列模块含启用的适用功能才显示。没有可见参数的页面自动隐藏。hide 可指定参数 ID 或原生分区 motion、feed、forage、thinking、snap、random、mouse。隐藏只改变入口，开关默认值由 settings 设置。
- 建议升级素材包时保持方案和参数 ID 稳定。修改名称、说明及页面分组可保留角色已填参数。无法识别的参数类型不会产生控件。新功能若需要引擎尚未支持的事件或行为，仍需扩展运行时及编辑器。
- Windows 端识别 platform 为 all、windows、android 的标记，缺省为共用。也可在条件中比较 `[self.platform]`。预装模板用 Windows 的 input.tap 即时摸头，Android 分支保留 input.clicks 两次。角色端的 input.clicks 仍独立统计连续点击。gestures.windowsPatEvent 指定预览及程序触发摸头采用的事件。
- role.observed 提供 event.action 和 event.role.distance。距离按两个显示框的间距除以观察者显示宽度计算。预装模板使用提起 4、开始滚动 5、进食 3。围观不再次广播。互动规则不读取角色名字。
- 经典 1.12 图片帧包可直接加载，在编辑器中选择升级功能配置后才转换。旧客户端不能保证读取 1.30。应用构建号与素材包版本各自独立。当前分支只实现 Windows 端。
