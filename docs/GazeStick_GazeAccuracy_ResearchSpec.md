# GazeStick — 오픈소스 시선 추적 정확도 재검증 & 라이브러리 조사 스펙 (v0.1)

**상태:** 조사·기획 완료 / 구현 전. 작성 2026-11-22.
**가정:** 이번 작업은 `docs/GazeStick_WebcamTracking_Plan.md`에서 2026-10-30에 폐기한 웹캠 폴백을 "바닥에서 다시" 검토하는 것. GazeStick(MIT, C#/.NET 8)에 다시 붙일 수 있는 **라이선스 호환 백엔드**를 찾고, 그 전에 **공통 정확도 측정 하네스**를 먼저 만드는 것이 목적. Beam은 여전히 기준선(reference)이며 대체 대상으로 광고하지 않는다.

---

## 0. 이 문서가 하는 일 / 하지 않는 일

- 한다: (1) 2026년 11월 기준 오픈소스 시선 추적 후보 수집·라이선스/활동성/정확도 주장 정리, (2) 지난 실패를 재해석할 측정 관점 정리, (3) 후보를 **같은 프로토콜**로 비교할 정확도 측정 하네스의 상세 스펙, (4) Go/No-Go 수치 기준과 마일스톤.
- 하지 않는다: 추론 모델 코드 작성, GazeStick 본체 수정, ViGEm/설정/UI 변경, 캘리브레이션 UX 구현. 이 문서 승인 후 M0부터 착수한다.

---

## 1. 왜 처음부터 다시 하는가

지난 M0은 MobileOne S0 하나를 스파이크로 돌리고 화면에 점을 겹쳐 **체감 A/B**로 판정해 폐기했다. 당시 판단 자체는 틀리지 않았을 수 있지만, 의사결정 근거가 재현·비교 가능한 형태로 남지 않았다.

이번에는 순서를 바꾼다.

> **측정 프로토콜 확정 → Beam으로 하네스 자체 검증 → 후보 2~3개 동일 조건 실측 → 수치 게이트로 판정.**

최신 문헌을 보면 웹캠 트래커의 실사용 정확도는 이미 "2° 근처"가 상한에 가깝다. Chiasm은 온라인 대규모(N=505)에서 평균 2.39cm(60cm 기준 약 2.28°), WebGazer는 같은 프로토콜에서 4.51cm, Labvanced 2.0은 중앙값 1.8°, WebEyeTrack은 20분 세션 후 8.72cm(L1)를 보고했다. 즉 "2~3°면 원래 한계"가 아니라 "2~3°도 잘 만든 쪽"이다. 따라서 질문은 "Beam 수준까지 올릴 수 있는가"가 아니라 **"스틱 제어에 필요한 오차 범위를 재현 가능하게 만족하는가"**가 되어야 한다.

### 1-1. 지난번 결과가 나빴을 수 있는 지점 (가설 — 측정으로 확인)

| 가설 | 왜 문제인가 | 이번 프로토콜의 대응 |
|---|---|---|
| 데이터셋 MAE를 실사용 정확도로 착각 | MobileOne S0의 12.58°는 **Gaze360 비교정 각도 오차**다. 화면 좌표 오차가 아니다. | 후보 표의 모든 수치에 "프로토콜"을 붙이고, 실측은 화면 cm/도 단위로만 비교 |
| 캘리브레이션 없이/있어서 비교가 섞임 | 개인 보정 전·후는 다른 문제다. | 캘리브 9점 → **별도 홀드아웃 13점 검증**을 강제 |
| 단일 세션·단일 조작자 체감 | 드리프트·조명·카메라 위치 변화가 빠지면 다음 날 무너진다. | 3회 세션, 헤드무브먼트 전후 검증, 조건 매트릭스 |
| 좌표계/화면 물리크기 오류 | 정규화 오차에 "30cm" 같은 고정값을 곱하면 세로 오차가 왜곡된다(tgaze가 실제로 self-audit에서 발견). | 실제 활성 화면 W/H(cm)와 시청거리 D(cm)를 측정해 기록 |
| 프레임 타임스탬프를 출력 시각으로 사용 | 추론 지연이 0ms로 찍혀 지연 문제를 놓친다(MICCAI 2026 harness가 지적). | 프레임 도착 시각 / 예측 발화 시각 분리 로깅 |
| 지표는 좋아졌는데 손 느낌은 나빠짐 | tgaze 사례: 정확도는 소폭 악화였지만 진짜 문제는 **화면 밖 튐**이었다. | off-screen jump rate, stick 오작동률을 별도 지표로 추가 |

---

## 2. 용어 및 단위 (이 문서에서만 이 뜻)

| 용어 | 정의 | 단위 |
|---|---|---|
| PoG | Point of Regard, 예측된 화면 상 응시점 | 정규화 `(x,y) ∈ [0,1]²` / 화면 px / cm |
| Spatial accuracy | 목표 지점과 예측점 사이 거리의 **지점별 중앙값**, 세션 평균 | cm |
| Angular accuracy | 같은 오차를 실제 시청거리로 각도 변환 | 도(°) |
| Spatial precision (SD) | 한 지점에서 예측점들의 자기 중심 기준 퍼짐 RMS | cm |
| RMS-S2S | 연속 샘플 사이 이동거리의 RMS (떨림/지터) | cm |
| Drift | 헤드무브먼트 유도 과제 전후 같은 지점의 예측 중심 이동 | cm, 벡터 |
| Capture clock | 예측을 만든 **원본 프레임**이 들어온 시각 | ns timestamp |
| Subject-macro | 프레임 수가 많은 사람에게 끌려가지 않게 "사람→지점→세션" 순으로 평균 | 통계 규칙 |

---

## 3. 후보 라이브러리 수집 (2026-11 기준)

조사 방법: GitHub API(라이선스/최근 push/stars), 공식 README, 논문·독립 검증 논문 교차 확인. **보고된 정확도는 반드시 프로토콜과 함께 적는다.**

### 3-1. 실사용 후보(shortlist) — MIT/Apache 계열만

| ID | 프로젝트 | 라이선스 / 활동 | 입력 → 출력 | C# 통합 경로 | 보고 정확도 (프로토콜) | 판정 |
|---|---|---|---|---|---|---|
| S1 | 자체 조합: MediaPipe FaceLandmarker + Huber/Ridge (iris를 **눈꺼풀 기준** 정규화 + head pose 보정) | MediaPipe Apache-2.0; 조합 코드는 자체 MIT | 프레임 → 478 랜드마크+iris → 정규화 PoG | landmarks는 ONNX/MediaPipe 네이티브, 회귀는 C# 구현 가능 | tgaze가 같은 계열로 라이브 1.3~2.1cm(9점 캘리브, 단일 조작자), MPIIFaceGaze 시간분할 3.19cm/3.65° — **참고치, 자체 실측 필요** | **1차 유력** |
| S2 | [EyeTrax](https://github.com/ck-zhang/EyeTrax) | MIT, 2026-02 push, ★357, PyPI 배포 | 프레임 → 눈/얼굴 특징 → Ridge → 화면 px; 9/5점·Lissajous·dense 캘리브, Kalman/EMA/KDE | Python 레퍼런스를 하네스에서 그대로 돌려 수치 확인 → 이후 회귀식만 C# 포팅 | 공식 수치 없음. 하네스로 실측 | **1차 비교 대상** |
| S3 | [WebEyeTrack / BlazeGaze](https://github.com/RedForestAi/WebEyeTrack) | MIT, 2026-08 push, ★68 | 얼굴+메트릭 헤드포즈 → BlazeGaze CNN → few-shot(k≤9) 개인화 → PoG | TF.js 모델 → ONNX 변환 검토 필요(변환 비용 존재) | GazeCapture 2.32cm(데이터셋), 실시간 2.4ms(iPhone14). 라이브 20분: 7.24→8.72cm(L1, WebGazer는 7.79→11.62cm) | **1차 비교 대상** |
| S4 | [yakhyo/gaze-estimation (MobileOne S0 등)](https://github.com/yakhyo/gaze-estimation) | MIT, 2026-11 push, ★221, ONNX 배포 | 얼굴 크롭 → pitch/yaw 회귀 | ONNX Runtime으로 C# 직접 추론(가장 쉬움) | MobileOne S0 4.8MB, Gaze360 MAE 12.58°(비교정 각도) / ResNet34 11.33° | **지난 실패 재현용 control** |
| S5 | [L2CS-Net](https://github.com/Ahmednull/L2CS-Net) | MIT, 마지막 push 2024-02, ★540 | 얼굴 → pitch/yaw 분류-회귀 | PyTorch weights → ONNX 변환 필요 | MPIIGaze 약 3.92°(2차 자료 인용, 원문 재확인 필요) | 후보(보류) |
| S6 | [GazeTracking](https://github.com/antoinelame/GazeTracking) | MIT, 2026-04 push, ★2.6k | 동공/홍채 기하 → 눈 위치/방향 | 기준선용으로만 | 정확도 주장 없음(정성적) | **sanity baseline** |

### 3-2. 조사만 / 제외 (중요: MIT 배포와 양립 불가)

| 프로젝트 | 라이선스/조건 | 왜 제외·참고인가 |
|---|---|---|
| [tgaze](https://github.com/taru104/tgaze) | source-available, **실행에도 권한 필요**, 상업 라이선스 미제공 | 코드는 못 쓰지만 **프로토콜·실패 기록이 가장 정직한 참고서**. REPORT8/metric 자audit 필독 |
| [OpenEyeTrack](https://github.com/martin-vasilev/OpenEyeTrack) | PolyForm Noncommercial 1.0 | 비상업만 허용 → GazeStick 배포 불가. 캘리브 13타깃/5런 + validation/QC 설계는 참고 |
| [EyeTheia](https://github.com/patherstevenson/EyeTheia) | GPL-3.0 | MIT 프로젝트에 정적/동적 결합 시 오염. 개인화 ONNX 아이디어만 참고 |
| [WebGazer](https://github.com/brownhci/WebGazer) | GPLv3, 2026-02 공식 유지 종료 | 통합 불가. **비교 기준선**으로만 가치 |
| [gazefocus](https://github.com/dhruva-nu/gazefocus) | MIT, Linux/Hyprland 전용 | 플랫폼 부적합. smooth-pursuit 캘리브(45초 Lissajous)가 고정 그리드보다 세로축 데이터가 풍부하다는 통찰만 차용 |
| Pupil Labs / EyeTrackVR / UnitEye / UniGaze | GPL·LGPL / IR 하드웨어 의존 / GPL / 비영리 | 배포·하드웨어 전제 불가 |
| Chiasm · Labvanced 2.0 · iMotions WebET 3.0 · SeeSo | 클로즈드 | **성능 upper-bound 참고**: Chiasm 2.39cm/2.28°, Labvanced 중앙값 1.8°, iMotions 2.1°. 소스 없음 |

### 3-3. 1차 라인업 결정

- **측정 대상:** S1(자체 MediaPipe+회귀), S2(EyeTrax), S3(WebEyeTrack). S4는 지난번 control로 그대로 포함.
- **기준선:** Beam 동일 프로토콜 측정(하네스 검증 + "이 정도면 스틱에 쓸 만하다"는 감각 재보정).
- S5/S6은 M2에서 시간 나면 추가, M0~M1에서는 제외.

---

## 4. 정확도 측정 프로토콜 (핵심 스펙)

### 4-1. 하네스 설계 원칙

1. **GazeStick 통합 없음.** 독립 실행형(권장: Python 3.11 + OpenCV + MediaPipe/ONNX Runtime)으로 캘리브→검증→CSV/JSON 출력까지 수행한다. ViGEm/설정/트레이/UI는 손대지 않는다.
2. **동일 프로토콜 강제.** 후보마다 같은 화면, 같은 타깃 좌표, 같은 샘플 수, 같은 필터, 같은 집계 코드를 쓴다. 프로토콜이 다르면 숫자를 비교하지 않는다.
3. **검증 지점은 캘리브에 쓰지 않는다.** 9점으로 학습 → 13점(나머지 4점 포함)으로 평가. 캘리브 점 재사용은 금지.
4. **프레임 소스 시각과 출력 시각을 분리 기록**하고, 모호하면 "하한값"으로 라벨링한다.

### 4-2. 환경 / 물리 스케일

| 항목 | 규칙 |
|---|---|
| 디스플레이 | 게임에 쓸 모니터 1대, 전체화면, Windows DPI 스케일 고정. GazeStick의 `Screen.Bounds`(가상 화면 좌표계)와 동일한 해상도/스케일을 메타데이터에 기록 |
| 물리 크기 | 화면 **활성 영역** W_cm × H_cm를 줄자로 실측(또는 EDID 확인 후 실측 교차). `30cm 고정` 금지 |
| 시청거리 D | 눈~화면 중심까지 줄자로 실측(cm). 세션마다 기록. 각도 변환에 실제 D 사용 |
| px↔cm | `cm_per_px_x = W_cm / 화면px폭`, `cm_per_px_y = H_cm / 화면px높이`. 정규화 오차는 W_cm/H_cm를 곱해 cm로 변환 |
| 웹캠 | 해상도(예 640×480), FPS 상한 30Hz 고정, 이름/드라이버 기록. 조명·안경·모자 상태 기록 |
| 자세 | 턱받침 없음(실사용 조건). 단, "head still" / "head movement encouraged" 구간을 구분 |
| 기준 좌표 | 타깃 좌표는 정규화 `[0,1]²`로 생성하고 px로 변환. 캘리브 9점: 중심 + 변 중점 4 + 모서리 4, 가장자리에서 10% 안쪽. 검증 13점: 동일 9점 + (0.3,0.3),(0.3,0.7),(0.7,0.3),(0.7,0.7). 최소 40px 여백 |

### 4-3. 세션 절차 (1회 세션 ≈ 6~8분)

0. **Beam reference run** — 하네스가 Beam을 같은 방식으로 읽을 수 있게 어댑터를 붙여 먼저 측정. 여기서 나온 수치가 "이 하네스가 얼마나 잘 측정하는지"와 스틱 감각 기준선이다.
1. **Camera check** — 얼굴 검출 확인 및 프레임 카운터 초기화. 실패 시 재시도.
2. **9점 캘리브레이션**: 중심 먼저, 나머지 8점 랜덤 순서. 타깃은 맥동하는 원+십자(주의 집중용), 1점당 3.1초, **800ms 이후** 샘플부터 학습에 사용.
3. **Acceptance check**: 동일 9점 재측정, 평균 오차 ≤3cm면 통과. 최대 3회 재시도, 실패해도 세션은 계속하고 실패 사실을 기록(탈락자 excluded bias 방지).
4. **Validation A (13점)**: 정적/맥동 타깃 1.5초/점, 랜덤 순서, 헤드 고정. **캘리브에 안 쓰인 4점이 반드시 포함**.
5. **Head-movement override**: 60초 × 3라운드, 머리 움직임을 유도하는 간단한 추적/슈팅 과제(Chiasm 프로토콜 차용).
6. **Validation B (13점)**: A와 동일 좌표·절차 반복 → drift 측정.
7. 세션 종료 후 원본 CSV 보존. **최소 3세션(가급적 3일에 걸쳐)**, 그중 1회는 조명/거리/디스플레이 스케일 중 하나를 의도적으로 바꾼 조건.

> 캘리브 타깃은 attractor(맥동)로, 검증 타깃은 정적 원으로도 한 번 더 측정해 "타깃 종류에 따른 오차"를 기록한다(Chiasm에서 정적 타깃으로 오차가 커진 현상 재현 여부 확인).

### 4-4. 샘플 필터·동기화

- 각 타깃 표시 후 **첫 500ms 버림** (시선 이동 시간).
- 연속 샘플 간 5cm 초과 점프는 버림(transparent reporting: 버린 개수도 기록).
- 세션 내 동일 좌표 중복 샘플은 첫 값만 유지.
- 각 지점의 중앙값에서 robust SD(1.4826 × MAD) 3배 초과 제거. 유효 샘플 <5개 또는 MAD=0인 점은 trim 없이 그대로 기록.
- 타임스탬프 3종 기록: `t_frame_arrival`(프레임 수신), `t_infer_done`, `t_target_onset`. `t_infer_done - t_frame_arrival`는 **하한 latency**로 표기(센서 노출 시각을 정확히 알 수 없기 때문). 브라우저용 rVFC capture clock 기법은 차용하되, 데스크톱 하네스에서는 필요 시 LED-포토다이오드 동기화 옵션으로 정확한 지연을 별도 측정한다.
- MediaPipe는 **비디오 모드**로 실행. 정지 이미지에 video 모드를 쓰면 프레임 간 상태가 섞여 오차가 크게 왜곡된다(tgaze가 10.4cm→2.6cm로 바뀐 실제 사례).

### 4-5. 지표 정의 (집계 순서: 샘플 → 지점 → 사람/세션)

정규화 예측 `g=(gx,gy)`, 목표 `t=(tx,ty)`, 화면 물리 크기 `W,H`(cm), 시청거리 `D`(cm).

| 지표 | 수식 / 계산 | 왜 필요한가 |
|---|---|---|
| Spatial accuracy (per point) | `median_i sqrt(((gxi-tx)W)² + ((gyi-ty)H)²)` | 체감 위치 오차. 이상치에 강함 |
| Angular accuracy | `atan2(e_cm, D)` 도. 각 화면 가장자리에서는 3D 벡터 사이 각도 `acos(a·b/‖a‖‖b‖)` 사용 | 데이터셋 각도와 같은 단위로 비교 |
| Spatial precision (SD) | `sqrt(var(x_cm)+var(y_cm))` | 오차가 "한쪽으로 치우침"인지 "흔들림"인지 분리 |
| RMS-S2S | `sqrt(1/(T-1) Σ‖p_{t+1}-p_t‖²)` | 스틱 떨림과 직결 |
| Drift A→B | 각 타깃의 `median(g-t)` 벡터 차이, 및 Validation B accuracy − A accuracy | 시간/자세 변화 내구성 |
| Off-screen rate | 예측이 `[0,1]²` 밖인 샘플 비율 + 5cm jump 비율 | "화면 밖으로 튀는" 치명적 결함 포착 |
| Valid sample rate | 필터 후 남은 샘플 / 전체 프레임 | 얼굴 손실·검출 실패율 |
| Latency | `t_infer_done - t_frame_arrival` p50/p95 (하한 표기) | 30Hz 스틱 입력에 필요한 반응성 |
| CPU/FPS | 평균 추론 시간, 실제 출력 FPS | 60fps 게임 중 오버헤드 확인 |

**Stick 관련 파생 지표(필수):** 기존 `StickMapper`의 데드존/감도/스무딩 수식을 하네스 analysis에 그대로 옮겨, 예측 PoG와 목표 PoG 각각의 stick 값을 계산한다.

- `center_spurious_rate`: 중앙 타깃에서 stick 출력이 0이 아닌 프레임 비율(데드존 0.1 기준).
- `stick_error_rms`: 13점에서 `‖stick(g)-stick(t)‖` RMS. 감도 1.0/스무딩 0.3 기본값으로 계산.
- `deadzone_margin`: 중앙 오차(cm)가 데드존 반경(정규화 0.1 × W_cm, H_cm)보다 작은지 여부.
- 예: 27인치 16:9(약 59.8×33.7cm), D=60cm에서 2°≈2.1cm → 정규화 X 0.035 / Y 0.062 → stick 오차 약 0.07/0.12. 데드존 0.1이면 중앙은 여전히 중립에 머무른다. **" 각도 오차가 있어도 스틱은 쓸 수 있다"는지를 이 지표로 판정한다.**

### 4-6. 통계 규칙

- 사람/세션별로 지점 값을 평균한 뒤, 세션 간 mean·median·95% CI를 낸다. 프레임 단위 평균은 사용하지 않는다(프레임 수 편향).
- 후보 간 비교는 **같은 세션·같은 타깃 시퀀스·같은 필터**에서만. 다른 논문의 수치와 직접 비교하지 않는다.
- 실패한 세션/캘리브 거부도 보고한다. 최고 성능만 골라 쓰지 않는다.
- 세션 간 변동폭(between-run band)을 먼저 측정해, 그보다 작은 차이는 "차이 없음"으로 처리한다(MICCAI 2026 harness에서 약 4.6° 변동이 관측됨).

### 4-7. 제안 Go/No-Go 게이트 (초안 — Beam reference run 후 확정)

| 지표 | 통과 기준 | 근거 |
|---|---|---|
| Median spatial accuracy | ≤ 2.5cm **and** ≤ 2.5° (실측 D 기준) | 최상위 웹캠 상용 1.8~2.3° 근처 + 스틱 데드존 계산 |
| p95 spatial error | ≤ 6cm | 화면 밖 튐·큰 오차 방지 |
| Spatial precision SD | ≤ 1.5cm | Chiasm 1.05cm 수준 |
| RMS-S2S | ≤ 1.5cm | Chiasm 1.29cm 수준 |
| Drift Δ (A→B) | ≤ 1.0cm | Chiasm 0.59cm 저하 수준 |
| Off-screen jump rate | ≤ 5% | tgaze 기본 모델 ~4~6% |
| Valid sample rate | ≥ 95% | 실시간 입력 연속성 |
| Latency p95 | ≤ 80ms (목표 50ms) | MICCAI 2026의 50ms 예산 참고 |
| Center spurious stick rate | ≤ 5% | 데드존 0.1에서 중립 유지 |
| **상대 기준** | 후보 median ≤ 2 × Beam median (같은 하네스) | Beam이 이 컴퓨터에서 잘 작동한다는 사용자 경험을 수치로 고정 |

**게이트 적용:** 위 조건을 3세션 중 **최소 2세션** 통과해야 M1 진행. 주 지표(median accuracy)는 어느 세션도 임계값의 1.5배를 넘지 않아야 한다. 하나라도 실패 시 해당 후보 폐기 또는 제한적 사용(예: "느리게 카메라 돌리기 전용")으로 범위 축소.

### 4-8. 산출물 포맷

`results/<candidate>/<session-id>/` 아래:

- `raw.csv` — 컬럼: `t_frame_arrival_ns, t_infer_done_ns, t_target_onset_ns, target_id, target_x_norm, target_y_norm, gaze_x_norm, gaze_y_norm, gaze_x_cm, gaze_y_cm, confidence, face_detected, head_yaw, head_pitch, head_roll, condition, dropped_flag`
- `metrics.json` — 위 지표 전체, 버린 샘플 수/이유, W_cm/H_cm/D, 화면 px, DPI 스케일, 웹캠 정보, git commit hash, 모델 파일 SHA256, 라이브러리 버전
- `report.html` — 13점 오차 맵(벡터), 오차 CDF, drift 벡터, 타임라인, stick 오작동 구간 하이라이트
- `comparison.md` — 후보×지표 표, 세션별 산점도, 게이트 통과/실패 표시

---

## 5. 하네스 구현 가이드 (M0 범위)

```
GazeAccuracyHarness/
  targets.py          # 9/13점 좌표, 표시 순서, 타이밍
  adapters/
    beam.py           # BeamTrackingService 이벤트를 같은 인터페이스로 래핑(참고용)
    eyetrax.py        # S2
    webeyetrack.py    # S3 (TF.js → ONNX 또는 프로세스 브리지)
    mobileone.py      # S4 control
    mediapipe_reg.py  # S1
  capture.py          # cv2.VideoCapture + t_frame_arrival 로깅
  metrics.py          # 4-5절 수식, 4-6절 집계 (unit-test 필수)
  report.py           # CSV/JSON/HTML
  run.py              # --candidate --session --condition ...
```

Adapter 계약(의사코드): `predict(frame_bgr, t_arrival_ns) -> {x_norm, y_norm, confidence, head_pose, t_done_ns}`. 모든 후보가 이 한 함수만 구현하면 되므로, 지표/필터/집계 코드는 후보와 무관하게 재사용된다.

`metrics.py`에는 최소 단위 테스트를 둔다: (1) 30cm 고정 스케일 버그 재현 케이스, (2) MediaPipe video/still 모드 차이를 인지하는 메타데이터 검증, (3) 캘리브 점이 validation 세트에 섞이면 예외 발생, (4) 완전히 동일한 예측=목표일 때 모든 오차 0.

---

## 6. 마일스톤

| 단계 | 내용 | 산출물 / 게이트 |
|---|---|---|
| **M0 — 하네스 & Beam 자기검증** | 타깃 표시, 캡처/동기화, CSV/JSON, metrics 단위테스트. Beam으로 3세션 측정 | 하네스가 Beam의 알려진 감각(약 1° 내외)을 재현하는지. latency lower-bound 표기 확인 |
| **M1 — 어댑터 2~3개** | S1, S2, S3 + S4 control 어댑터. 동일 세션으로 1회씩 스모크 테스트 | 모든 후보가 같은 포맷으로 raw.csv 생성, 캘리브 실패 처리 포함 |
| **M2 — 정식 shootout** | 3세션 × 조건 매트릭스, 드리프트 과제 포함 | 후보별 metrics.json + comparison.md. 4-7절 게이트 판정 |
| **M3 — 결정 & 이관 스펙** | 통과 후보에 대해서만 `WebcamTrackingService` 설계 문서 작성(별도 문서). 실패 시 이유를 1절 가설에 되먹임 | Go/No-Go 기록. 통과 시 UI 캘리브 설계는 사용자 시각 검증 게이트 유지 |

---

## 7. 수동 검증 체크리스트 (사용자가 직접)

1. 줄자로 실측한 W_cm/H_cm/D가 `metrics.json`에 정확히 들어갔는지 확인.
2. 캘리브 9점과 검증 13점 좌표가 겹치지 않는지(4점 추가) 눈으로 확인.
3. 타깃 표시 직후 500ms 구간이 raw CSV에서 제외되었는지 확인.
4. Beam reference run의 중앙 오차가 체감과 맞는지 확인(하네스가 잘못 측정하면 이후 결과 전부 무효).
5. 헤드무브먼트 전후 Validation A/B 오차 맵을 비교해 drift가 눈에 띄게 커지지 않는지 확인.
6. 오프스크린 점프 구간이 실제 화면에서 튐으로 보이는지 영상/로그 대조.
7. stick 파생 지표가 "가운데를 볼 때 스틱이 가만히 있다"는 체감과 일치하는지 확인.
8. 후보 간 비교가 같은 날·같은 조건에서 이루어졌는지 확인(세션 간 변동폭 밴드 기록).
9. 실패 세션도 결과에 포함됐는지 확인(최고 성능만 남기지 않았는지).

---

## 8. 범위 외

- GazeStick 본체 코드, ViGEm 출력, UI/캘리브 화면, 설정 키 변경.
- IR 하드웨어/헤드마운트 트래커, Tobii TGI 백엔드(별도 문서).
- 모델 재학습·파인튜닝(M3 이후 과제).
- 웹캠을 "마우스 커서/클릭" 대체로 만드는 것 — 이번 목표는 **아날로그 스틱 입력**이다.

---

## 9. 출처 (조사 근거)

- Chiasm 대규모 검증 & WebGazer 동일 프로토콜 비교: https://arxiv.org/html/2611.04946
- Capture clock / latency 측정 방법론 & benchmark harness: https://papers.miccai.org/miccai-2026-sat/paper/DEMI_025.pdf
- WebEyeTrack 논문(2.32cm GazeCapture, 20분 드리프트): https://ar5iv.labs.arxiv.org/html/2508.19544
- tgaze 프로토콜·실패 기록·metric audit: https://github.com/taru104/tgaze
- OpenEyeTrack 캘리브/validation 설계(비상업 라이선스): https://github.com/martin-vasilev/OpenEyeTrack
- gazefocus smooth-pursuit 캘리브 근거: https://github.com/dhruva-nu/gazefocus
- yakhyo MobileGaze ONNX 가중치/MAE: https://github.com/yakhyo/gaze-estimation
- Evaluation metrics 정의: https://www.mdpi.com/1424-8220/18/9/3151
- Labvanced 2.0 정확도(중앙값 1.8°): https://www.labvanced.com/content/research/en/lab-notes/2026-10-webcam-eyetracking-2-0/
- 라이선스/활동성: GitHub API 조회(2026-11-22).

---

## 10. 라이선스·안전 고지 (프로젝트 방침)

이 문서는 내부 작업 문서이며, 이후 README·UI·About·GitHub 템플릿을 작성/수정할 때 아래 내용을 반드시 반영한다.

**Prerequisites:** Beam 백엔드를 기준선으로 쓸 경우, 사용자는 공식 Beam Eye Tracker 앱이 설치되어 있고 **유효한 구독/라이선스로 활성화**되어 있어야 한다(SDK는 로컬 Beam 서버에 연결하는 클라이언트). 웹캠 백엔드는 Beam 구독 없이 동작하지만, 이 문서만으로 배포가 승인된 것은 아니다.

> **Non-Medical Device Disclaimer:** "This software and the underlying Beam Eye Tracker SDK are not medical devices. They are not intended, nor should they be used, to replace professional medical advice, diagnosis, or treatment."

> **High-Risk Use Prohibition:** "This software must not be used in high-risk environments or safety-critical applications where any software malfunction or interruption could lead to personal injury, loss of life, or physical/environmental damage."

> **Data & Gaze Notice:** 시선·웹캠 프레임은 이 로컬 하네스/애플리케이션에서만 처리되어 컨트롤러 매핑에 사용되며, 승인되지 않은 원격 로깅·업로드는 하지 않는다.

DLL 배포 시 `beam_eye_tracker_client.dll`은 패키지에 포함해야 하며, MIT 외 라이선스(GPL/PolyForm/Noncommercial) 코드는 어떤 형태로도 GazeStick에 결합하지 않는다.
