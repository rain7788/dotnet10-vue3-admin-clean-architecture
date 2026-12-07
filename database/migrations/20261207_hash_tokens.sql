-- 令牌只保存摘要：token_access.token / token_refresh.token 改为保存 SHA-256 摘要（Base64Url 无填充，43 个字符）
-- 已签发的明文令牌就地转换为摘要，现有登录会话保持有效。
-- 应用升级后数据库中不再出现令牌明文；未执行本脚本时旧会话会失效，用户重新登录即可。

UPDATE `token_access`
SET `token` = REPLACE(REPLACE(TRIM(TRAILING '=' FROM TO_BASE64(UNHEX(SHA2(`token`, 256)))), '+', '-'), '/', '_')
WHERE CHAR_LENGTH(`token`) <> 43;

UPDATE `token_refresh`
SET `token` = REPLACE(REPLACE(TRIM(TRAILING '=' FROM TO_BASE64(UNHEX(SHA2(`token`, 256)))), '+', '-'), '/', '_')
WHERE CHAR_LENGTH(`token`) <> 43;
