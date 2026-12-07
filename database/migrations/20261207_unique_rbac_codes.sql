-- 角色、菜单、权限编码改为唯一索引
-- 编码参与后端接口权限校验（PermissionCodes），重复编码会让授权结果不可预期；服务层的重复检查无法防住并发写入。
--
-- 执行前先确认没有重复数据，以下查询都应返回空：
--   SELECT `code`, COUNT(*) FROM `sys_role` GROUP BY `code` HAVING COUNT(*) > 1;
--   SELECT `code`, COUNT(*) FROM `sys_menu` GROUP BY `code` HAVING COUNT(*) > 1;
--   SELECT `code`, COUNT(*) FROM `sys_permission` GROUP BY `code` HAVING COUNT(*) > 1;
-- 存在重复时先人工合并或改名，再执行本脚本。

ALTER TABLE `sys_role`
  DROP INDEX `ix_sys_role_code`,
  ADD UNIQUE KEY `idx_sys_role_code` (`code`);

ALTER TABLE `sys_menu`
  ADD UNIQUE KEY `idx_sys_menu_code` (`code`);

ALTER TABLE `sys_permission`
  DROP INDEX `ix_sys_permission_code`,
  ADD UNIQUE KEY `idx_sys_permission_code` (`code`);
