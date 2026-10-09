-- Expand qr_value column to accommodate cryptographically signed HMAC-SHA256 tokens
ALTER TABLE public.qr_codes ALTER COLUMN qr_value TYPE VARCHAR(512);
