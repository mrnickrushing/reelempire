-- Sign in with Apple on Android: Apple's answer ties up here for ten minutes until the phone that asked unloads it.
-- `state` = SHA-256 of a key kept on that phone; `nonce` (from the token) = SHA-256 of "nonce:" + the key. Keyed by
-- state and token so a stray answer under the same state can't take the berth of the real one.
CREATE TABLE IF NOT EXISTS apple_berths (
  state   TEXT    NOT NULL,
  token   TEXT    NOT NULL,
  nonce   TEXT    NOT NULL,
  given   TEXT    NOT NULL DEFAULT '',
  refresh TEXT    NOT NULL DEFAULT '',   -- Apple's refresh token, so Delete account can end the sign-in
  at      INTEGER NOT NULL,
  PRIMARY KEY (state, token)
);
CREATE INDEX IF NOT EXISTS apple_berths_at ON apple_berths (at);
