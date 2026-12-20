# Code signing policy

[简体中文](#代码签名政策) · [Privacy policy](PRIVACY.md) · [Windows releases](https://github.com/QixDoNG/DeskRewind/releases)

**DeskRewind Studio 0.5.0 and earlier previews are unsigned.** We are seeking support from the SignPath Foundation for future Windows releases. The project has not yet been approved. The Foundation has not signed these downloads.

For the [0.5.0 preview](https://github.com/QixDoNG/DeskRewind/releases/tag/v0.5.0-preview), compare the ZIP’s SHA-256 digest with the [published checksum](docs/release.md). The checksum helps you spot a different file. It cannot establish the publisher’s identity.

## Who reviews a release

| Role | Responsible maintainer |
| --- | --- |
| Committer and code reviewer | [QixDoNG](https://github.com/QixDoNG) |
| Signing approver | [QixDoNG](https://github.com/QixDoNG) |

DeskRewind is an independent project with a single maintainer. The maintainer reviews outside contributions before merging and must approve each signing request manually. Repository and signing accounts must use multi-factor authentication.

## How future signed releases will work

1. The maintainer reviews the exact source revision and build scripts. The [Windows workflow](.github/workflows/windows.yml) builds and tests the project on a GitHub-hosted Windows runner.
2. Only the project's own `DeskRewind-Studio.exe` is in scope. The approver checks the repository, commit, workflow result, product name and version before authorizing a signing request. A pull request alone cannot authorize signing. The Codex runtime and third-party executables are outside this policy.
3. Before publishing, the maintainer checks the Windows Authenticode signature and timestamp on the returned executable, verifies the extracted package and computes the checksum of the **final** ZIP. A signed build will get a distinct release with its signer identified. We will keep previously published files intact.

For releases approved and signed under the Foundation program, the attribution will be **Free code signing provided by [SignPath.io](https://signpath.io/), certificate by [SignPath Foundation](https://signpath.org/)**. The certificate would identify SignPath Foundation as publisher. A signature verifies the origin and integrity of the signed binary. It does not guarantee the absence of bugs or security issues.

## 代码签名政策

**DeskRewind Studio 0.5.0 及更早的预览版均未签名。** 我们正在为后续 Windows 版本申请 SignPath Foundation 的支持。现有下载包没有获得基金会签名。下载后可按[发行说明](docs/release.md)核对压缩包的 SHA-256 校验值。校验值能帮助发现文件差异，不能证明发布者身份。

[QixDoNG](https://github.com/QixDoNG) 是本项目的独立维护者，负责提交代码、审核外部贡献，并逐次人工批准签名。仓库和签名账户均须启用多因素认证。

今后若获批准，签名只涵盖从公开源码构建的 `DeskRewind-Studio.exe`。每次签名前，维护者须核对提交、构建记录、产品名和版本号。签名后还须验证签名和时间戳，解压检查成品，再为最终压缩包计算校验值。签名版将另行发布，旧版原件继续保留。

届时签名服务由 SignPath.io 提供，证书署名 SignPath Foundation。有关对话、图片和联网行为，请参阅[隐私说明](PRIVACY.md#隐私说明)。
