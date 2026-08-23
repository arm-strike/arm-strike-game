# Unity Kinect 入力の実機受入を行う

Status: `ready-for-human`

自動テスト完了後に、Bridge の[実機受入課題](https://github.com/arm-strike/kinect-bridge/blob/feat/kinect-integration-v1/.scratch/arm-strike-docs/issues/04-hardware-acceptance.md)と合わせて実施する。

- 10分連続で平均25fps以上、通信タイムアウトなし、キュー過剰蓄積なしを確認する。
- 外部映像で入力反映の中央値・最大値を複数回記録する。
- パンチの取りこぼし・二重発火、人物離脱、Bridge 再起動、Kinect 切断/復帰、Receiver 再バインドを確認する。
- 障害継続時間の開始・継続・解除、10秒の再起動案内、再起動後待機時間、終端案内を確認する。
- 実機通過前は完了にせず `ready-for-human` を維持する。
