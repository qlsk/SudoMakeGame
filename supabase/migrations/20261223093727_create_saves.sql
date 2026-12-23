-- 계정마다 하나인 게임 진행 데이터
create table public.saves (
    user_id uuid primary key default auth.uid() references auth.users (id) on delete cascade,

    -- 마지막으로 로그인한 게임의 번호. 번호가 같은 게임만 저장할 수 있어 오래된 진행이 새 진행을 덮어쓰지 못함
    session_id uuid not null,

    -- 게임 진행 JSON(처음 시작한 계정은 첫 저장 전까지 null)
    data jsonb,

    updated_at timestamptz not null default now(),

    -- 지나치게 큰 데이터를 올리지 못하게 막음(1MB)
    constraint saves_data_size check (octet_length(data::text) <= 1048576)
);

-- 저장할 때마다 서버 시각을 기록
create function public.set_saves_updated_at()
returns trigger
language plpgsql
set search_path = ''
as $$
begin
    new.updated_at := now();
    return new;
end;
$$;

create trigger saves_updated_at
before update on public.saves
for each row execute function public.set_saves_updated_at();

-- 로그인한 플레이어만 자기 행을 읽고 쓸 수 있음(지우기는 계정을 지울 때 함께 처리)
alter table public.saves enable row level security;

revoke all on public.saves from anon, authenticated;
grant select, insert, update on public.saves to authenticated;

create policy "자기 진행만 읽기" on public.saves
for select to authenticated
using ((select auth.uid()) = user_id);

create policy "자기 진행만 만들기" on public.saves
for insert to authenticated
with check ((select auth.uid()) = user_id);

create policy "자기 진행만 고치기" on public.saves
for update to authenticated
using ((select auth.uid()) = user_id)
with check ((select auth.uid()) = user_id);
