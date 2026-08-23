# Arm Strike Kinect Input Context

Arm Strike Game はBridgeが発行するKinect状態を、安全な汎用入力とスタッフ向け運用状態へ変換するコンテキストである。

## Language

**Kinect障害エピソード**:
Kinect連携が利用不能になった検出時点から、正常な接続状態へ復旧するまでの連続した障害期間。
_Avoid_: タイムアウト、通信エラー

**障害継続時間**:
Kinect障害エピソードの開始から現在までの累計時間。障害理由の変化やBridge再起動ではリセットしない。

**再起動後待機時間**:
スタッフがBridgeを再起動した後、新しいsessionの接続復旧を待つ10秒間。

**中立入力**:
Kinectからの操作をゲームへ渡さない安全な入力状態。
