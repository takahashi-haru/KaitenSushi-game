-- 遊ばれた回数の表。1回ごとではなく「同じ内容が何回あったか」だけを残すので、個人の動きは分からない
CREATE TABLE IF NOT EXISTS plays (
  site TEXT NOT NULL,         -- web（専用サイト）/ unityroom
  day TEXT NOT NULL,          -- 日本の日付
  kind TEXT NOT NULL,         -- open（開いた）/ start（始めた）/ end（終わった）
  mode INTEGER NOT NULL,      -- 0 初級 / 1 中級 / 2 高級
  result TEXT NOT NULL,       -- caught（つかまった）/ knocked（ぶつかった）/ clear（クリア）
  sec INTEGER NOT NULL,       -- 生き残った秒数（切り捨て）
  n INTEGER NOT NULL,         -- 回数
  firsts INTEGER NOT NULL,    -- そのうち、はじめて来たブラウザの数
  todays INTEGER NOT NULL,    -- そのうち、その日はじめてのブラウザの数
  PRIMARY KEY (site, day, kind, mode, result, sec)
);

-- 高級のみんなのランキング。1行が1つの記録。見せるのは100位までだが、101位より下の記録も消さない
CREATE TABLE IF NOT EXISTS ranks (
  id INTEGER PRIMARY KEY AUTOINCREMENT,   -- 小さいほど先に出した記録（同じ秒数なら、先に出したほうが上）
  ms INTEGER NOT NULL,                    -- 生き残った時間（1000分の1秒）
  name TEXT NOT NULL,                     -- 本人が入れた名前
  owner TEXT NOT NULL,                    -- 同じブラウザの記録かを見分けるための印（元の番号には戻せない形）
  token TEXT NOT NULL UNIQUE,             -- 開店のときに渡した券。1枚で1つの記録だけ
  site TEXT NOT NULL,                     -- web（専用サイト）/ unityroom
  day TEXT NOT NULL,                      -- 日本の日付
  hidden INTEGER NOT NULL DEFAULT 0       -- 1 にすると、ランキングに出さない（おかしな名前や記録のとき）
);
CREATE INDEX IF NOT EXISTS ranks_owner ON ranks (owner, name);
