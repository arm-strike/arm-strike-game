# Unity の有界 Kinect パケットパイプラインを実装する

Status: `ready-for-agent`

## Scope

- 一件上書き Receiver を、到着時刻付き FIFO（16件）へ置き換える。
- 最古破棄、100ms期限、最大8件/1ms、session/frame/timestamp 検証を実装する。
- `KinectPacketPipeline` を Unity/UDP Adapter から分離してテスト可能にする。

## Acceptance Criteria

- burst の有効パケットを古い順に処理し、重複・逆転・旧 session・期限切れを理由別に診断する。
- セッション遷移と不正プロトコルで入力を安全に中立化する。
- 設定の実効値とキュー状況を診断できる。

Protocol authority: [kinect-bridge specification](https://github.com/arm-strike/kinect-bridge/blob/feat/kinect-integration-v1/.scratch/arm-strike-docs/spec.md)
