-- root 계정으로 실행합니다. 신규 설치 시 아래 비밀번호를 변경하세요.
-- 이미 ba_server 계정이 있다면 기존 비밀번호는 변경되지 않습니다.
CREATE USER IF NOT EXISTS 'ba_server'@'localhost'
IDENTIFIED BY 'REPLACE_WITH_YOUR_LOCAL_PASSWORD';

GRANT SELECT, INSERT, UPDATE
ON grab_eat.*
TO 'ba_server'@'localhost';

SHOW GRANTS FOR 'ba_server'@'localhost';
