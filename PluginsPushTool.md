# 插件推送工具 PluginPushTool 使用文档
## 流程
项目编译(可选) -> 加密dll -> 引擎自检 -> 版本写入 -> 生成Hash -> git提交(可选)
## 选项
- **跳过编译：** 若无需重新编译dll，可勾选跳过编译
  >若选择跳过编译，dll必须为未加密过的版本。
- **启用git本地提交：** 若生成结束，需直接commit，可勾选启动git本地提交，勾选后可填写提交日志
  >勾选为外包插件后，无法启用git本地提交。
- **选择项目：** 需要编译的uproject
- **外包：** 编译外包版本插件时勾选
- **加密时限：** 编译外包版本插件时请选择加密时限
- **编译引擎：** 构建引擎所使用的脚本对应的引擎版本
  >软件根据系统注册表 `SOFTWARE\Epic Games\Unreal Engine\Builds` 查找引擎的 _Build_ 版本和安装路径。
- **目标引擎：** 构建插件的目标引擎
  >软件根据系统注册表 `SOFTWARE\EpicGames\Unreal Engine` 查找引擎的 _Epic_ 版本和安装路径。
- **BuildID：** 构建插件的目标引擎的 _BuildID_
- **自定义：** 需自定义目标引擎的 _BuildID_ 时勾选
- **uplugin：** 请选择项目中的/引擎中的插件，否则将不在编译范围内
- **插件版本：** 请自定义新的版本号
- **+ ：** 可选择多个插件同时进行推送
- **- ：** 在推送列表中移除选定的插件
- **推送日志：** 勾选 _启用git本地提交_ 后，可填写推送日志，在 _git提交_ 时自动附加该日志信息
## 编译
通过 _Build.bat_ 调用 _Unreal Build Tool (UBT)_ 执行引擎和项目的 C++ 编译任务，以下为运行 _Build.bat_ 时的编译参数
- 编译平台 Win64
- 编译环境 Development
- 编译项目 -Project="`uprojectPath`"
- 编译目标 -Target="UnrealEditor"
- 编译选项 -BuildPlugin
## 加密
带有加密标志位文件 _DacImporter.exe_ 的插件将在编译结束后对dll自动进行加密
> 详情请参考插件 _PluginValidator_ 模块。
## 引擎自检
1. 直接启动 _.uproject_ 项目，以检查引擎和插件的完整   
2. 启动引擎版本为 **_uproject_ 链接的引擎的 _BuildVersion_**  
3. 启动参数包含   
   - -NoVerifyModules 
   - -ProjectOnly 
   - -SkipBuild 
   - -NoHotReload
>注意：引擎自检时将启动引擎，为避免触发自动更新，软件启动过程中会 **劫持** _Robocopy_，正常退出软件后会恢复系统 _Robocopy_ 状态。
## 生成哈希
为插件生成Hash校验文件 _VerifyInfo.json_，按照当前规则以下文件不参与校验
- 带有以下结尾
  - .pdb
  - .exp
  - .bat
  - .pyc
  -  fmod.d
  -  VerifyInfo.json
- 文件夹内的所有文件
  - /Intermediate/
  - /_gsdata_/
  - /Logs/
  - /.git/
  - /Source/
  - /Logs/
> - 可通过安装目录下 _.config_ 文件进行手动配置哪些文件不参与校验。
> - 校验逻辑详情请参考 `UpdatePlugins` 插件。
## git提交
git提交仅提交至本地仓库，请手动推送至开发分支后，再遴选至release分支
>以下插件的仓库在 _cg1server_ 服务器上自动拉取 _Release_ 分支最新的提交，其他插件请登录服务器以通过版控软件手动拉取最新提交：
>- CommonUtility
>- MMAssetLibrary_II