# Unity の Kinect 入力 Coordinator とジェスチャー一意性を実装する

Status: `ready-for-agent`

## Scope

- `KinectInputRig` を毎フレーム一度だけ更新する Coordinator にする。
- 同じ Kinect frame の再評価を止め、左右別 `attackSequence` と0.16秒互換パルスを実装する。
- Tracked 限定品質ゲート、基準 frame、中立化、timestamp/frame gap の履歴リセットを実装する。

## Acceptance Criteria

- 1ジェスチャーにつき左右それぞれ一回だけ sequence が増える。
- 人物ロスト、正規化失敗、Tracking ID/session/epoch 変更、タイムアウトで中立状態を最低1 Unity frame 維持する。
- 攻撃/チャージのモーション時間と Unity 時間ベースのパルス/クールダウンが分離される。
