-- Üye silme: üye satırı silinmez, deleted_at ile işaretlenir.
-- Faturalar, ödemeler ve geçmiş ders kayıtları üyeye bağlı olduğu için muhasebe geçmişi korunur.
-- 01, 02 ve 03 dosyalarından sonra bir kez çalıştırın; tekrar çalıştırmak zararsızdır.
BEGIN;
ALTER TABLE studio.members ADD COLUMN IF NOT EXISTS deleted_at timestamptz;
CREATE INDEX IF NOT EXISTS members_active_idx ON studio.members(id) WHERE deleted_at IS NULL;
-- Backend rolü yalnızca silme işaretini koyabilir; satırı tamamen silemez.
GRANT UPDATE (deleted_at) ON studio.members TO studio_backend;
COMMIT;
