# Unity Kinect 入力パイプライン仕様

Status: `ready-for-agent`

Kinect、追跡対象、UDP/JSON の正本は[kinect-bridge の仕様](https://github.com/arm-strike/kinect-bridge/blob/feat/kinect-integration-v1/.scratch/arm-strike-docs/spec.md)に置く。この文書は Unity の受信、入力変換、ジェスチャー、診断、Kinect 連携運用の正本であり、ゲームへの入力利用は扱わない。両仕様の `main` へのマージ時には、相互リンクを両方とも `main` に切り替える。

## Problem Statement

現行の Receiver は UDP 受信スレッドで `latestPayload` 一件だけを保持するため、Unity の `Update()` 前に到着した中間パケットが上書きされる。また Input Provider は同じ `LatestFrame` を描画フレームごとに再評価し得るため、モーションと攻撃パルスの取りこぼし・重複が起き得る。

## Current Implementation

- `KinectBridgeReceiver` は `127.0.0.1:5005` を受信し、ロック付きの最新 payload 一件を `Update()` で処理する。FIFO、年齢制限、処理予算、受信/処理 fps 診断はない。
- 同一 session 内の `frameId` の重複・逆転は破棄するが、旧 session の再到着防止はない。
- `KinectBridgeReceiverInputProvider` は Unity frame 単位のガードであり、同じ Kinect frame を複数描画フレームで評価し得る。現行の攻撃 bool パルスは0.16秒、クールダウンは0.30秒。
- 現行は `Inferred` を許容し、無効フレーム時にチャージを保持する。Tracking ID の猶予は0.5秒で、Kinect 不能時は Keyboard への自動フォールバックがある。
- `PlayerInputState` は `turnAxis`、charge、左右 attack bool を持つ。旋回は既存互換経路として残るが正式な Kinect 入力仕様から除外する。

## Solution

UDP 受信を有界 FIFO にし、メインスレッドで順序付き・予算付きに処理する。`KinectInputRig` を毎フレーム一度だけ入力を更新する Coordinator とし、受理済み Kinect frame ごとに一度だけジェスチャーを評価してキャッシュ状態を公開する。

## User Stories

1. Unity として、短時間に複数の UDP パケットが届いても古い順に処理したい。
2. Unity として、遅延が蓄積したときは古い姿勢より最新性を優先したい。
3. 入力利用者として、同一 Kinect frame が再評価されず、1ジェスチャーが攻撃一回だけになることを期待する。
4. 入力利用者として、人物ロスト、通信異常、無効な関節状態で入力が安全に中立化されることを期待する。
5. 運用者として、受信・受理・処理率、キュー、破棄理由、状態遷移を診断できるようにしたい。
6. 展示スタッフとして、Kinect障害エピソードの障害継続時間を確認したい。
7. 展示スタッフとして、障害が10秒続いたときにランチャーでBridgeを再起動するよう案内されたい。
8. 展示スタッフとして、Bridge再起動後も復旧しない場合に終端状態を明確に知りたい。
9. Unity として、Bridgeの状態理由が変わっても障害継続時間を誤ってリセットしたくない。
10. Unity として、従来v1の正常パケットを状態なしでも復旧として扱いたい。
11. Unity として、`tracked:false` とKinect障害を区別して入力を安全に中立化したい。
12. ランチャーとして、人の操作によるBridge再起動だけを担当し、自動再起動をしないようにしたい。
13. 保守担当として、Kinect障害の理由、継続時間、再起動後待機時間をログに残したい。
14. 実機検証者として、通常・切断・Bridge再起動・復旧不能の各運用を受け入れ確認したい。

## Implementation Decisions

- `KinectPacketPipeline` と `KinectInputCoordinator` をテスト可能なモジュールとし、UDP/Unity 依存は Adapter に閉じ込める。`KinectInputRig` は唯一の Coordinator として、(1) `Time.unscaledDeltaTime` で既存パルス/クールダウンを更新、(2) FIFO 処理、(3) 新規 frame のジェスチャー評価、(4) キャッシュ更新を一度だけ行う。`ReadState()` はキャッシュを返すだけにする。
- FIFO は到着時刻付き raw datagram を16件まで保持し、満杯時は最古を破棄する。100ms 超過パケットを破棄する。1 Unity frame で最大8件、全パケット処理（取り出しから判定・診断まで）に1msを使う。パケットは分割せず、完了後に予算を判定する。値は Inspector の `KinectInputRig` に集約し、再初期化で反映する暫定値である。
- 同一 session は増加する `frameId` のみを受理する。重複・逆転は破棄する。新 session へ遷移すると入力を中立化し、旧 session は全再初期化まで廃止済み集合に保持する。
- `timestampMs` の同値・逆転はプロトコル不正として完全中立化する。`frameId` 欠番または100ms超の timestamp 差はサンプルギャップとして、モーション履歴とチャージ姿勢の継続時間だけをリセットする。latched `chargeHeld`、既発火パルス、クールダウンは維持する。
- 中立化を伴う遷移（タイムアウト、人物ロスト、正規化失敗、Tracking ID/session/epoch 変更、プロトコル不正）を検出した frame は以降を処理せず、中立状態を最低1 Unity frame 維持する。次の有効 frame は基準取得だけに使い、その次から判定を再開する。不正パケットは watchdog を更新しない。
- 攻撃・チャージの品質ゲートは左右の肩・肘・手の6関節がすべて `Tracked` であること。`Inferred`/`NotTracked` を含めば `NormalizationInvalid` として中立化する。手首と shoulderCenter はプロトコル構造として検証するが品質ゲートには使わない。
- 姿勢・モーションの時間は Kinect `timestampMs` 差分で進め、攻撃 bool パルスとクールダウンは `Time.unscaledDeltaTime` で進める。左右別の単調な `attackSequence` を内部で増加させ、既存 bool は発火後0.16秒だけ互換出力する。同時成立は左右とも発火可能とする。
- 有効な単調増加パケットは、Tracking ID ロック中に別人物であっても通信生存時計を更新する。Bridge の `sensorStatus` が未知、または状態エラーなら中立化する。v1 互換のため status 未指定は従来仕様として受理する。Bridge 停止は1秒の通信タイムアウトで判定する。
- 本番では Keyboard/Dummy へ自動フォールバックせず、中立入力と障害表示を使う。Keyboard/Dummy は開発・保守用。旋回は Legacy 互換モジュールに隔離し、無効状態では `turnAxis=0` とする。
- Kinect障害エピソードは、`sensorStatus=disconnected`/`error`、未知の `sensorStatus`、通信タイムアウト、`skeleton_stream_stalled` の検出で開始する。起動直後の `initializing` は開始しないが、既存エピソード中の `initializing` は継続する。障害理由が変化しても障害継続時間をリセットしない。
- エピソードは、対応プロトコルの新規パケットで `sensorStatus=connected` を確認した時点、または `sensorStatus` 未指定の正常な従来v1パケットを受理した時点で解除する。後者の `tracked:false` は通信とSkeleton Streamの復旧を示すが、入力は中立のままにする。
- Unityは障害継続時間が10秒に達するとランチャーの「Bridgeを再起動」操作を案内する。ランチャーは人の操作でBridgeを終了・再起動し、起動失敗を表示・記録する。新しい `sessionId` の受信後は累計を維持したまま再起動後待機時間を別に10秒測り、未復旧ならKinect連携利用不可・展示停止・技術担当への連絡を案内する。自動Bridge再起動は行わない。責務境界は[ADR 0001](../../docs/adr/0001-kinect-fault-escalation-responsibilities.md)を参照する。
- Receiver の停止/再開はライブ状態と FIFO だけをリセットする。全 Kinect 入力再初期化で session 情報を消去する。診断値と attack sequence は明示リセット時だけ初期化する。

## Testing Decisions

- 単体: FIFO 順序、16件超過の最古破棄、100ms期限、重複/逆転/旧 session、session/epoch 遷移、frame gap、timestamp 異常、最低1 frame 中立を検証する。
- 単体: 同一 frame の一回評価、左右独立 sequence、0.16秒パルス、クールダウン、基準 frame、Tracked 限定、タイムアウト・人物ロスト・不正 JSON の中立化を検証する。
- 結合: UDP burst、Receiver 再開、Bridge 再起動、Kinect 切断/再接続、状態パケットと1秒タイムアウト、障害エピソードの開始・継続・解除、再起動後待機時間、終端案内を検証する。
- 実機: Bridge 仕様の受入試験に加え、fps、キュー深さ、破棄理由、攻撃取りこぼし/二重発火、ログと診断キャプチャを確認する。実機通過前は `ready-for-human` とする。

## Out of Scope

- ゲームルール、スコア、制限時間、勝敗、演出、ゲーム UI、シーン、オブジェクト挙動。
- `turnAxis`/`turnDirection` を新しい正式 Kinect 入力として採用すること。
- Bridge 側のセンサー・追跡・UDP/JSON の正本変更。

## Further Notes

### 診断と個人データ

`receiveFps`、`processingFps`、`acceptedFps` を直近2秒で分離し、累計、理由別破棄、キュー現在/最大、最後の session/frame、攻撃 sequence、エラーを保存する。診断キャプチャは通常無効、明示操作時のみ最大60秒・100MB、ローカルで最大7日。raw payload、処理結果、判定指標を再生可能に保存し、調査終了後は早期削除する。

### `needs-info`

- FIFO の16件、100ms、最大8件/1ms、通信タイムアウト1秒、500ms Watchdog は実機試験で確定する暫定値。
- 具体的な攻撃・チャージ閾値、Kinect 個体/USB 適合、OS/ドライバー詳細、受入結果は未確認である。

### 実装・受入の区別

Current Implementation に記載した現行コード以外は目標仕様であり未実装。ゲーム側でこの汎用入力をどう使うかは未確定である。
