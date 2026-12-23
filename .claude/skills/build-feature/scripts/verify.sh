#!/bin/bash
# 컴파일, 전체 EditMode 테스트, 포맷을 검사한다(파일은 고치지 않음)
# 종료 코드: 0 통과, 1 실패, 2 에디터 연결 안 됨, 3 플레이 모드가 켜져 있음

ROOT=$(git -C "$(dirname "$0")" rev-parse --show-toplevel) || exit 2
cd "$ROOT" || exit 2

# 컴파일이 시작되기를, 끝나기를 기다리는 최대 시간(초)
START_WAIT=${VERIFY_START_WAIT:-15}
COMPILE_WAIT=${VERIFY_COMPILE_WAIT:-120}

OUT=$(mktemp -d)
trap 'rm -rf "$OUT"' EXIT

editor_status() { unity command editor status --json 2>/dev/null; }
compile_status() { unity command script recompile_status --json 2>/dev/null; }

# JSON 한 줄에서 값 하나를 꺼낸다
field() { printf '%s' "$1" | grep -oE "\"$2\": *\"?[A-Za-z0-9]+" | grep -oE '[A-Za-z0-9]+$' | head -1; }

# 컴파일이 끝나기를 기다린다. 인자를 주면 시작된 것을 확인할 때까지 함께 기다린다
wait_compile() {
    local started=$SECONDS state busy id
    while :; do
        # 다시 로드하는 동안에는 연결이 끊겨 상태가 비어 있음
        state=$(editor_status)
        busy="$(field "$state" compiling)$(field "$state" domainReloadInProgress)"
        now=$(field "$state" codeLoadCount)
        [ "$busy" != falsefalse ] && has_compiled=1
        [ "$now" != "$loads" ] && [ -n "$now" ] && has_compiled=1
        if [ "$busy" = falsefalse ]; then
            id=$(field "$(compile_status)" id)
            [ -n "$id" ] && [ "$id" != "$last_id" ] && has_compiled=1
            [ -z "$1" ] || [ "$has_compiled" = 1 ] && return 0
            [ $((SECONDS - started)) -ge "$START_WAIT" ] && return 1
        fi
        [ $((SECONDS - started)) -ge "$COMPILE_WAIT" ] && return 1
        sleep 0.5
    done
}

# 1. 에디터를 건드려도 되는지 확인
status=$(editor_status)
mode=$(field "$status" playMode)
if [ -z "$mode" ]; then
    echo "에디터: 연결할 수 없음"
    exit 2
fi
if [ "$mode" != stopped ]; then
    echo "에디터: 플레이 모드가 켜져 있음($mode). 아무것도 실행하지 않음"
    exit 3
fi
loads=$(field "$status" codeLoadCount)
last_id=$(field "$(compile_status)" id)
has_compiled=0
failed=0

# 2. 포맷 검사는 에디터를 쓰지 않으므로 동시에 실행
dotnet format sudomakegame.sln --verify-no-changes --severity warn --include Assets/01.Scripts/ > "$OUT/format" 2>&1 &
format_pid=$!

# 3. 마지막 컴파일보다 새로운 스크립트가 있는지 확인
newest_dll=$(ls -t Library/ScriptAssemblies/Assembly-CSharp.dll Library/ScriptAssemblies/Assembly-CSharp-Editor.dll 2>/dev/null | head -1)
needs_compile=0
if [ -z "$newest_dll" ] || [ -n "$(find Assets/01.Scripts -name '*.cs' -newer "$newest_dll" -print -quit)" ]; then
    needs_compile=1
fi

# 4. 바뀐 파일을 가져오고 컴파일이 끝나기를 기다림
unity command asset refresh > "$OUT/refresh" 2>&1
sleep 1
wait_compile
compile=$?

# 바뀐 스크립트가 있는데 컴파일이 시작되지 않았으면 강제로 시작
if [ "$compile" = 0 ] && [ "$needs_compile" = 1 ] && [ "$has_compiled" = 0 ]; then
    unity command script recompile > "$OUT/refresh" 2>&1
    wait_compile started
    compile=$?
fi

result=$(compile_status)
if [ "$compile" != 0 ]; then
    echo "컴파일: 시작되지 않았거나 시간 안에 끝나지 않음. 에디터 상태를 확인할 것"
    tail -5 "$OUT/refresh"
elif [ "$(field "$result" compilationFailed)" != false ]; then
    compile=1
    echo "컴파일: 실패"
    printf '%s' "$result" | node -e '
        let text = "";
        process.stdin.on("data", d => text += d).on("end", () => {
            let errors = [];
            try { errors = JSON.parse(text).errors ?? []; } catch { console.log(text); }
            for (const e of errors.slice(0, 20)) console.log(typeof e === "string" ? e : JSON.stringify(e));
        });'
else
    echo "컴파일: 통과(코드 로드 $loads → $now)"
fi

# 5. 컴파일이 안 됐으면 이전 코드로 테스트하게 되므로 건너뜀
if [ "$compile" = 0 ]; then
    unity command test run > "$OUT/test" 2>&1
    code=$?
    # 통과하면 결과가 JSON 배열("status":"Passed")로, 예전 CLI는 표("  Passed  ")로 나옴
    passed=$(grep -oE '"status": *"Passed"' "$OUT/test" | wc -l)
    [ "$passed" -eq 0 ] && passed=$(grep -cE '  Passed  ' "$OUT/test")
    # 실패하면 "Tests Failed: 2 of 306 tests failed"로 나오므로 전체에서 실패를 뺌
    summary=$(grep -oE 'Tests Failed: [0-9]+ of [0-9]+' "$OUT/test" | head -1)
    if [ -n "$summary" ]; then
        set -- $(printf '%s' "$summary" | grep -oE '[0-9]+')
        passed=$(($2 - $1))
    fi
    if [ "$code" = 0 ] && [ "$passed" -gt 0 ]; then
        echo "테스트: 통과 ${passed}개"
    else
        failed=1
        echo "테스트: 실패(통과 ${passed}개, 종료 코드 $code)"
        if [ -n "$summary" ]; then
            grep -A60 'Tests Failed' "$OUT/test" | sed 's/^Error: *//' | head -60
        elif grep -qE '  Failed  ' "$OUT/test"; then
            grep -E -A4 '  Failed  ' "$OUT/test" | head -60
        else
            tail -15 "$OUT/test"
        fi
    fi
else
    failed=1
    echo "테스트: 실행하지 않음"
fi

# 6. 포맷 결과
if wait $format_pid; then
    echo "포맷: 통과"
else
    failed=1
    echo "포맷: 실패"
    grep -E '(error|warning) ' "$OUT/format" | sort -u | head -20
fi

exit $failed
