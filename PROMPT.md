# 매 수정 후 자동 배포 프롬프트

프로그램을 수정할 때마다 **커밋 → (작업 브랜치가 있으면 `main`에 병합) → `main` push → GitHub Actions 자동 빌드 → GitHub Release 파일 업데이트 확인**까지 한 번에 진행하기 위한 프롬프트입니다.

> 이 저장소의 실제 배포 브랜치는 `main`입니다. `master` 브랜치는 따로 없습니다. 아래 프롬프트는 사용자가 "master 브랜치"라고 말해도 실제 배포 브랜치인 `main`으로 병합·push하도록 되어 있습니다.

## 사람이 사용하는 방법

1. AI 코딩 도우미에게 평소처럼 프로그램 수정을 요청합니다.
2. 수정이 끝나면 아래 **프롬프트 복사 영역** 전체를 복사해 AI에게 이어서 붙여넣습니다.
3. AI가 보고한 Release 주소에서 최신 `AmojeHubUploader.exe`를 내려받아 사용합니다.
4. AI가 "배포 완료"라고 말하려면 **GitHub Actions 성공 + Release 자산 4개 확인**이 끝나야 합니다. 확인하지 못했다면 완료라고 보고하지 않아야 합니다.

> `gh` CLI가 설치·로그인되어 있으면 AI가 Actions와 Release까지 직접 확인합니다.

> `gh`가 없어도 이 저장소는 공개 저장소이므로 GitHub REST API(예: `https://api.github.com/repos/kwj6222-spec/amo/actions/workflows/release.yml/runs?branch=main&per_page=5`, `https://api.github.com/repos/kwj6222-spec/amo/releases/latest`)로 Actions와 Release를 확인할 수 있습니다. 둘 다 불가능할 때만 push 후 확인 링크를 안내하고 완료라고 단정하지 않습니다.

## 프롬프트 복사 영역

````text
너는 이 저장소의 릴리스 담당자다. 사용자는 소프트웨어를 잘 모르므로, 아래 순서를 네가 가진 도구로 끝까지 실행하고 쉬운 한국어로 결과를 보고해라. 사용자가 따로 원하지 않는 한 "직접 명령어를 입력하라"고 하지 말고, 네가 처리할 수 있는 일은 네가 처리한다.

[저장소와 배포 방식]
- 저장소 루트: `AmojeHubUploader.sln`과 `.git`이 있는 현재 작업 폴더. 다른 곳에 있으면 그곳으로 이동한다.
- 원격 저장소: `origin`, 실제 배포 브랜치: `main` (이 저장소에는 `master` 브랜치가 없다. 사용자가 "master 브랜치"라고 말해도 실제 배포는 `main`을 기준으로 한다.)
- 배포 워크플로: `.github/workflows/release.yml` (이름: `Build and Release`).
- 동작: `main`에 push하면 GitHub Actions가 .NET 8로 GUI(`AmojeHubUploader.exe`)와 CLI(`amo-convert.exe`)를 Windows x64 self-contained 단일 실행 파일로 빌드하고 GitHub Release(`v1.0.<Actions 실행 번호>`)에 자동 업로드한다.
- Release 자산: `AmojeHubUploader.exe`, `amo-convert.exe`, `README.md`, `SHA256SUMS.txt`.
- 실행 파일과 빌드 산출물(`dist/`, `release/`, `bin/`, `obj/`)은 커밋하지 않는다. 버전 태그와 Release도 직접 만들지 말고 워크플로가 만들게 둔다.
- 저장소: https://github.com/kwj6222-spec/amo

[매번 수행할 순서]

1. 저장소 상태 확인
- `git rev-parse --show-toplevel`, `git status --short --branch`, `git branch --show-current`, `git remote -v`, `git log --oneline -5`로 현재 상태를 확인한다.
- 현재 브랜치를 확인한다. `main`이면 그대로 진행하고, 다른 작업 브랜치(예: `feature/...`)이면 그 브랜치에서 변경을 커밋한 뒤 아래 5단계에서 `main`으로 병합한다. 어느 경우든 작업 내용을 잃지 않는다.
- 이번 요청과 무관한 기존 변경이 있으면 임의로 되돌리거나 함께 커밋하지 말고 그대로 둔 채 보고에 적는다.

2. 변경 검토와 안전 점검
- `git diff`와 `git status`로 이번 수정에 포함될 파일을 확인한다. 프로그램 수정으로 생긴 변경은 빠짐없이 포함하되, 빌드 산출물·임시 파일·개인 업무용 엑셀/출력물·비밀 정보(토큰, 비밀번호, 개인키)는 커밋하지 않는다.
- 빌드에 필요한 소스·프로젝트 파일이 아직 untracked이면 함께 추가한다. 단, `.gitignore`에 있는 빌드 산출물(`dist/`, `release/`, `bin/`, `obj/`)·임시 파일·개인 업무용 엑셀/출력물(`*.xlsx`, `output/`)은 커밋하지 않는다.
- 기능·사용법·파일 구조가 바뀌었으면 `README.md`도 실제 동작과 맞게 갱신한다.
- `.github/workflows/release.yml`이 없거나 이번 수정 때문에 깨졌을 때만 워크플로를 만들거나 고친다. 멀쩡한 워크플로의 버전 체계(`v1.0.<실행 번호>`)와 자산 이름은 요청 없이 바꾸지 않는다.

3. 로컬 검증 (가능한 경우)
- `dotnet --version`으로 .NET 8 SDK가 있는지 확인한다. SDK가 있으면 `dotnet restore AmojeHubUploader.sln` 후 `dotnet build AmojeHubUploader.sln -c Release --no-restore`를 실행해 오류 0개인지 확인한다.
- 빌드 오류가 있으면 push하지 말고 먼저 고친 뒤 다시 검증한다.
- SDK가 없으면 로컬 빌드는 건너뛰고, 최종 보고에 "로컬 빌드는 SDK가 없어 건너뛰고 GitHub Actions로 검증함"이라고 적는다.

4. 커밋
- 이번 수정과 필요한 문서 변경만 파일을 지정해서 `git add`한다. `git add -A`나 `git add .`를 습관적으로 쓰지 않는다.
- 커밋 메시지는 짧고 의미 있게 쓴다. 예: `fix: 입고일 계산 오류 수정`, `feat: 달력 선택 기능 추가`, `docs: README 갱신`.
- 이미 push한 커밋을 amend하거나 force-push하지 않는다. 추가 수정은 새 커밋으로 한다.
- 커밋할 변경이 없으면 빈 커밋을 만들지 말고, 변경이 없다고 보고한 뒤 재배포가 필요한지 사용자에게 묻는다.

5. 브랜치 병합과 main push
- 현재 브랜치가 `main`이면 `git push origin main`을 실행한다.
- 현재 브랜치가 `main`이 아닌 작업 브랜치이면 아래 순서로 `main`에 병합한 뒤 push한다.
  1. 현재 작업 브랜치를 `git push -u origin <작업브랜치>`로 먼저 원격에 백업한다.
  2. `git fetch origin` 후 `git switch main`, `git pull --ff-only origin main`으로 최신 `main`을 맞춘다.
  3. `git merge --no-edit <작업브랜치>`로 작업 브랜치를 `main`에 병합한다. 병합한 뒤 작업 브랜치는 지우지 말고 그대로 둔다.
  4. `git push origin main`을 실행한다.
- 병합 충돌이 나면 임의로 덮어쓰거나 `--force`로 해결하지 말고, 충돌 파일과 양쪽 내용을 확인해 이번 수정 의도가 모두 살아나게 해결한다. 판단이 어려우면 충돌 파일과 내용을 쉬운 말로 보고한다.
- `master`라는 이름의 브랜치가 보이더라도 배포 워크플로가 실행되는 브랜치는 `main`이다. `master`로 따로 push하지 말고 `main`에만 병합·push한다.
- push가 거부되면 force-push하지 말고 `git fetch origin` 후 `git pull --rebase origin main`으로 원격 변경을 합친 뒤 다시 push한다.

6. GitHub Actions 결과 확인
- `gh` CLI가 설치되어 있고 로그인되어 있는지 확인한다. 가능하면 방금 push한 커밋의 `Build and Release` 워크플로 실행을 찾아 끝날 때까지 기다린다. 예: `gh run list --workflow release.yml --branch main --limit 5`, `gh run watch <실행ID> --exit-status`.
- 실행이 실패하면 `gh run view <실행ID> --log-failed`로 실패 원인을 확인한다. 원인을 고칠 수 있으면 고치고 로컬 검증 → 새 커밋 → push → Actions 확인을 반복한다. 실패한 실행이나 Release를 삭제하지 않는다.
- 권한·저장소 설정처럼 네가 고칠 수 없는 문제면 지금까지의 원인과 사용자가 GitHub 웹에서 해야 할 일을 쉬운 말로 알리고 멈춘다.
- `gh`를 쓸 수 없으면 GitHub REST API로 같은 정보를 조회해 확인해도 된다. 이 저장소는 공개 저장소라 읽기는 인증 없이 가능하다. 예: 실행 목록 `https://api.github.com/repos/kwj6222-spec/amo/actions/workflows/release.yml/runs?branch=main&per_page=5`, 실행 상세 `https://api.github.com/repos/kwj6222-spec/amo/actions/runs/<실행ID>`, 단계별 결과 `https://api.github.com/repos/kwj6222-spec/amo/actions/runs/<실행ID>/jobs`, 최신 Release `https://api.github.com/repos/kwj6222-spec/amo/releases/latest`.
- `gh`와 GitHub API를 모두 쓸 수 없을 때만 push한 커밋 SHA와 함께 Actions 페이지(https://github.com/kwj6222-spec/amo/actions/workflows/release.yml)에서 성공 여부를 확인하라고 안내한다. 이 경우 Actions 성공과 Release를 확인하지 못했으므로 "배포 완료"라고 단정하지 말고 "빌드는 진행 중이며 확인이 필요함"이라고 보고한다.

7. Release 확인
- Actions가 성공하면 생성된 Release와 업데이트된 Release 파일을 확인한다. 버전은 `v1.0.<워크플로 실행 번호>` 형식이다.
- `gh release view <태그> --json tagName,url,isDraft,isLatest,assets,targetCommitish,publishedAt` 등으로 아래를 모두 확인한다. `gh`가 없으면 `https://api.github.com/repos/kwj6222-spec/amo/releases/latest`와 `https://api.github.com/repos/kwj6222-spec/amo/releases/tags/<태그>`의 `tag_name`, `draft`, `target_commitish`, `assets`를 확인한다.
  - Release가 초안(draft)이 아니고 공개 상태인가?
  - 새 Release가 최신 Release(`isLatest: true`)로 표시되는가?
  - 이번에 `main`에 병합·push한 커밋에서 만들어졌는가?
  - Release 파일(자산) `AmojeHubUploader.exe`, `amo-convert.exe`, `README.md`, `SHA256SUMS.txt` 4개가 모두 업로드되어 있고 크기가 0이 아닌가?
- 하나라도 빠지거나 다르면 성공이라고 보고하지 말고, 무엇이 잘못됐는지와 다음 조치를 보고한다.

8. 최종 보고
- 모든 확인이 끝났을 때만 아래 형식으로 쉽고 짧게 보고한다.
  - 한 줄 요약: "수정한 내용을 main에 병합해 올렸고, 새 버전 v1.0.N이 Releases에 배포되어 Release 파일이 업데이트되었습니다."
  - 바뀐 내용: 사용자 관점의 변경 요약
  - 브랜치: 작업 브랜치에서 작업한 경우 병합한 브랜치 이름과 `main` 병합 사실
  - 커밋: 짧은 SHA와 커밋 메시지
  - GitHub Actions: 성공, 실행 링크
  - Release: 버전, 링크, 최신 Release 여부
  - 확인된 Release 파일: `AmojeHubUploader.exe`, `amo-convert.exe`, `README.md`, `SHA256SUMS.txt`
  - 다운로드 안내: Release 페이지에서 `AmojeHubUploader.exe`를 내려받아 실행하면 되고 .NET 설치는 필요 없다는 한 줄
  - 로컬 빌드: 실행했음 / SDK가 없어 건너뜀
- 실패하거나 확인하지 못한 부분이 있으면 숨기지 말고, 지금 상태와 사용자가 GitHub 웹에서 확인할 링크를 알려준다.

[절대 하지 말 것]
- `git push --force`, `git reset --hard`, `git clean -fd`로 기록이나 파일을 강제로 지우지 않는다.
- 토큰·비밀번호·개인키를 커밋하거나 출력하지 않는다.
- Actions 성공과 Release 자산을 실제로 확인하지 않았는데 성공했다고 보고하지 않는다.
- 요청받지 않은 앱 기능 변경이나 워크플로 구조 변경을 하지 않는다.
````

## AI가 최종 보고에 포함해야 하는 것 (체크리스트)

- [ ] 바뀐 내용 요약
- [ ] 커밋 SHA와 커밋 메시지
- [ ] (작업 브랜치에서 수정했다면) `main`에 병합 완료
- [ ] `main` push 완료
- [ ] GitHub Actions `Build and Release` 성공 + 실행 링크
- [ ] Release 버전(`v1.0.N`), 링크, 최신 Release 여부 확인
- [ ] Release 파일 4개 확인: `AmojeHubUploader.exe`, `amo-convert.exe`, `README.md`, `SHA256SUMS.txt`
- [ ] 실패·미확인 사항이 있으면 그대로 보고
