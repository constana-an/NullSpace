# HANDOFF — C6-MECH（机制物件外观）

分支 `art/c6-mech`（基于 31b26f31），工作区 `~/Dev/NullSpace-c6merge`。2026-12-06。

## 0. 一句话

纸拉门 ×5、冰面 11 条、立门 TF_YARD / TF_COURT、箱子 ×6、电源标牌（就是评审 §2-10 的红色 ⊐ / ⊏）全部换成雪宿的木 / 铁 / 纸材质；冰墙只检查、不改。碰撞零变化（91 个场景 13388 行 `Collision/` 完全相同），29 个编译房间全部 FRESH，EditMode 4501/4501、C6 PlayMode 过滤全绿。

## 1. 逐项

| 项 | 做了什么 | 文件 |
|---|---|---|
| 箱子 ×6（+ 沙盒所有 1 m Box） | `SM_SnowInnMech_Crate_100`：蜂蜜色杉木板 + 深色护角条 + 铁护角 + 两侧草绳把手 + 铁扣 + 盖板横撑；1244 tris（预算 1500），包围盒正好 ±0.5 m。经 ArtParts `objectId` 换网格：碰撞体 / 刚体 / MovableBody 不动，外观跟随刚体（PlayMode 实测穿门、落地都跟着走）；`MovableBodyVisuals` 照常染色 | `Art/Models/Parts/SnowInnMech/SM_SnowInnMech_Crate_100.fbx` |
| 纸拉门 ×5（GUESTC / GUESTD / GUESTE + 沙盒） | `SM_SnowInnMech_Shoji_300x260`（448 tris）/ `_700x260`（704 tris）：框（kamachi）、分扇竖框（2 / 4 扇）、组子（kumiko）正好压在纸着色器的格线上（风格把 `_Cell` 设为 (0.25, 2.6/6)、`_Bar` 0.014，两者同源）；纸面渲染器保留（剪影照旧画在纸上，可读性不变）。**提示（§2-6）**：框内一圈 `ShojiCueRim`（unlit），玩家拿着灯笼靠近**未点亮、可点亮**的面板时由 `SnowInnShojiPresenter` 渐暖发光（4.2 m 开始，1.6 m 满，带轻微呼吸）；点亮后熄灭 | `SM_SnowInnMech_Shoji_*.fbx`、`Scripts/Rendering/SnowInnShojiPresenter.cs` |
| 冰面（HALL / LANE / FLIP / BATHG / GUESTE / HIDE / STOREIN / STOREK + 沙盒 Ice A / B / R） | 室内长冰槽两条长边加深色杉木槽沿（11 × 5.5 cm）+ 内沿一道霜白 + 铁钉，读作"有边的冰槽、会滑"；按冰槽逐条生成 FBX，靠墙的边不加、在托盘框处截断。冰本体（`SHD_SnowInn_Ice`）不动 | `SM_SnowInnMech_IceRail_*.fbx` ×13 |
| 红色 ⊐ / ⊏（§2-10） | **查明**：是 `PowerSign_<plateId>`（灰盒电源标牌：象牙板 + 红色门形符号 + 灯），平躺在冰槽里的压板旁。**改法**：风格实现 `IPowerIndicatorStyle`，标牌换成深杉木牌 + 铁框 + 铜钉（`SM_SnowInnMech_PowerPlaque`，332 tris），门形符号改用目标门的框色（红框门 = 漆红，固定门 = 黄铜），灯与门楣上的电源灯是同一个灯罩（同材质同尺寸），和门楣灯一套语言；若标牌压在冰上，自动挪到冰槽旁第一个不在冰上的位置 | `Scripts/Editor/SnowInnLevelStyle.Mech.cs` |
| 立门 TF_YARD / TF_COURT（+ 沙盒 TwoFace / Art） | `SM_SnowInnMech_Gate`（冠木门，1688 tris）：石础 + 铁箍柱、贯（nuki，2.20–2.44 m）、冠木（3.23–3.45 m）、短柱 + 脊木 + 带雪的两坡顶、搏风板。2.2 m 门洞完全净空（柱从 \|x\| 1.10 起，贯从 2.20 起）。两面的门牌移到贯与冠木之间（y 2.84，放大 1.2 倍）当作门匾，远处可读；有"PLAYER ONLY"等门规字的那面，门匾自动上移 / 缩小避开 | `SM_SnowInnMech_Gate.fbx`、`SnowInnLevelStyle.Mech.cs` |
| COURT 入口红柱（§2-12） | **查明**：是 TF_COURT 正面（红框、可重连）的门框侧面，从 COURT 入口正好侧视成一根红 / 深蓝柱。**改法**：门的红框半保留（CONNECT 选中闪烁要用），外侧用 `Gate_Backing` 木料包住，从入口看是木柱 + 石础；固定那半的深蓝框换成门柱。碰撞没动 | 同上 |
| 冰墙 ×4 | 只检查：三幕 `icewall_store` / `icewall_storein` 都清楚可读；PlayMode 融化（沙盒 Melt）冰座出蒸汽、渐隐、箱子落地，正常。**未改** | — |
| 沙盒 | 以上全部同时作用于 `Sandbox_SnowInn_{Ice,Melt,Shoji,Footprints,TwoFace,Art}_01`（同一套 ArtParts / 风格代码） | — |

ArtParts：35 条，全部 note 以 `[C6-MECH]` 开头，连续一块（在 `parts` 末尾、`swaps` 之前）。由 `Tools/Blender/ch6/mech/make_artparts.py` 从关卡 JSON 生成（幂等，只改自己那块，其他行逐字节不变）。

## 2. 前后对照图（全部 jpg）

目录 `Screenshots/art_shots/c6_mech/`：`baseline/after/`（基线 PNG，62 张）、`final/*_compare.jpg`（前 | 后 | 参照三联，62 张）、`final/sheet_fin_*.jpg`（按类拼的总览）。机位文件 `Tools/ArtShots/c6_mech.json`（生成脚本 `make_shots.py`）：19 个主机位 × 黄昏 / 夜 / 清晨 + 5 个沙盒机位。

| 类 | 图 | 说明 |
|---|---|---|
| 箱子 | `box_{hall,gueste,store}_{dusk,night,dawn}_compare.jpg` | 灰盒立方 → 木箱；夜里偏暗但轮廓、铁角仍清楚，与榻榻米 / 木地板明度区分开 |
| 冰面 | `ice_{hall,lane,bathg,storek}_*` | 槽沿让冰槽有厚度和边；BATHG / STOREK 原来躺在槽里的红 ⊐ 变成槽边的木牌 |
| 冰面（室外） | `ice_{yard,court}_*` | 室外是石砌水渠，本线不加木沿（见 §5）；COURT 画面里能看到新门 |
| 纸拉门 | `shoji_{guestc,guestd,gueste}_*` | 框更细更像拉门，组子与纸上格线对齐，剪影不受影响 |
| 立门 | `tf_yard_{front,far,back}_*`、`tf_court_{entry,front}_*` | 冠木门 + 雪顶 + 门匾；`tf_court_entry` 红柱 → 木柱 |
| 冰墙 | `icewall_{store,storein}_*` | 无变化（只检查） |
| 沙盒 | `sb_{ice_tray,ice_box,shoji,twoface,melt}_compare.jpg` | `sb_ice_tray` 最能看出 ⊐ 的变化 |

PlayMode 运行时（`Screenshots/c6_mech_probe/`，探针 `AgentScripts/MechProbe.cs`）：
- `probe_ice.jpg`：推箱上冰 → 滑过 A_01↔B_01 → 停在 B 的压板（x 25.5）；网格是新箱子，跟随刚体。
- `probe_shoji.jpg`：拿灯远处（cue 0.00）→ 靠近东面板（cue 1.00，框暖光）→ 放上灯座点亮（门剪影 + "已发现 B-1"，cue 归零）。
- `probe_melt.jpg`：冰座 0 → 0.5 → 融化（蒸汽）→ 消失、箱子落地。

## 3. 自检

- **Blender QA**（`Tools/Blender/ch6/mech/AssetQA.json`）：19 个 FBX + `mech.blend` 全部 PASS（z-fighting / 法线 / UV / 预算）。剩余 warning 均为预期：轴心居中（箱子必须居中给 objectId；纸拉门以纸面为原点；标牌以牌面为原点）、零件互相贴合处的背靠背面、槽沿木纹平铺 UV 重叠（平铺贴图，不烘焙）、几处纯色槽（cue / 铁 / 霜）。三角面：箱 1244、门 1688、纸拉门 448 / 704、标牌 332、槽沿每条 400–520。
- **引擎内灰盒图**：每类零件先在引擎里出图（本轮按工单无需批准），定稿后的成品即上面 `final` 的图。
- **碰撞指纹**：`LevelSceneFingerprint.GenerateAndDumpBatch`，before（把我的 ArtParts / 风格改动暂存后生成）对 after：91 个场景，`Collision/` 13388 行完全相同；只有 7 个 SnowInn 场景有非碰撞变化；新增行里没有 Collider；箱子那几行只变了 MeshFilter / 材质（BoxCollider、Rigidbody 原样）。门楣灯已改回 `shadows=Off`，与灰盒一致。指纹在 `Logs/fp_mech/{before,after}/`。
- **编译房间**：29 间 `manifest.json` 的 hash 与 `ihash.py` 一致，全部 FRESH。
- **测试**：`Tools/verify.sh`（生成 + EditMode）4501/4501；`FILTER='LevelC6|IceLoopBusyPlayTests|SnowInn' SHARDS=1 SOLVER=0 Tools/verify.sh play-only` 全绿（16 个类，约 600 s）；`python3 Tools/art_check.py --staged` ok。
- **碰撞提案**：`Tools/Blender/ch6/inn/briefs/c6_mech_collision.json`，**空**（门柱多出门框碰撞体的部分只有 3–14 cm，薄于胶囊半径；若试玩发现柱角穿模，再把两根门框碰撞体扩到 \|x\| 1.10–1.46、厚 ±0.14，由 lead / 玩法线决定）。
- 磁盘：交付时空闲 36 GB。

## 4. 代理定

1. **改了 `SnowInnLevelStyle.cs` 一行**（不在明确可改清单内）：`Decorate` 末尾调用 `InstallMech(ctx)`，类改成 `partial`。实现全部在新文件 `SnowInnLevelStyle.Mech.cs`。原因：组子格线参数、门匾位置、电源标牌外观都只能在风格层做（电源标牌在 ArtParts 之后才生成，ArtParts 摆不上去）。
2. **电源标牌走 `IPowerIndicatorStyle` 外观接口**，不走 ArtParts。
3. **YARD 原有 Codex 立门 `SM_YD_YardDoor`**：我的条目隐藏了它的两个渲染器（`YARD_TF_HipSnow`、`YARD_TF_WoodAndIndigo`），它在 ArtParts 里的条目保留未删，以免和 E2 线冲突；两套只能留一套，lead 合并时定。
4. **室外冰（YARD / COURT / BFRONT）不加木沿**：那里是石砌水渠 / 池，木槽沿不合；只在室内长冰槽加。方形小冰块也不加。
5. **COURT 红柱**只做外观（木料包住红框外侧），不移门；从入口看门柱仍在视轴上（布局问题，见 §6）。
6. **沙盒 Acts 的箱子**仍是灰盒（Acts 沙盒不是 SnowInn 风格关卡，不在 ArtParts 范围内）。
7. 门匾 = 原门牌搬位 + 放大，没有新做匾额模型（文字仍是门牌系统生成，中英切换不受影响）。

## 5. 没做的 / 原因

- 冰本体着色器（厚度、高光）没改：`SHD_SnowInn_Ice` 不在本线可改文件里，且槽沿 + 霜边已经让"有边、会滑"读出来。如果还要更亮的高光，需要 L2 / 着色器归属方。
- 冰墙未改（工单只要求检查，三幕都清楚）。
- 没有外部素材（全部 Blender 程序建模 + 烘焙），无需登记 ThirdPartyLicenses。

## 6. 需要 lead 处理

1. **TF_COURT 在 COURT 入口的视轴上**：从 COURT_S 进来正对门柱侧面。外观已改成木柱，但若要彻底不挡，需移 TF_COURT 或 COURT_S（改关卡生成脚本，不在本线范围）。
2. YARD 的 Codex 立门条目与本线门二选一（见 §4-3）。
3. 预先存在的审计提醒（不是本线引入）：`LevelC6ExteriorWallsPlayTests.CourtEastWall_HoldForward_StaysInCourt` 单项 149 s，应标 `[Exhaustive]`。
4. 工作区里有一批不是我改的 `.meta` 变更（C1M_ImpossibleFinish、SnowInnExteriorE2、CompiledSnowInn 的 Light.exr.meta）和 `Tools/test_timings.json`，我没有提交，请自行处理。
5. ArtParts 三条美术线的块合并时，本线块在 `"swaps"` 之前、以 `[C6-MECH]` 开头，可用 `make_artparts.py` 重新生成。

## 7. 重跑

```bash
/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/ch6/mech/build_mech.py
python3 Tools/Blender/ch6/mech/make_artparts.py
python3 Tools/Blender/ch6/mech/make_shots.py && Tools/art_shots.sh Tools/ArtShots/c6_mech.json --before-dir Screenshots/art_shots/c6_mech/baseline/after --out Screenshots/art_shots/c6_mech/final
```
