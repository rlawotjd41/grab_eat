-- Grab_Eat 데이터베이스 생성
CREATE DATABASE IF NOT EXISTS grab_eat
DEFAULT CHARACTER SET utf8mb4
DEFAULT COLLATE utf8mb4_0900_ai_ci;

USE grab_eat;


-- 1. 유저 정보
CREATE TABLE IF NOT EXISTS users (
    user_id INT AUTO_INCREMENT PRIMARY KEY,
    login_id VARCHAR(50) NOT NULL UNIQUE,
    password_hash VARCHAR(255) NOT NULL,
    nickname VARCHAR(20) NOT NULL UNIQUE,
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP
);


-- 2. 아이템 정보
CREATE TABLE IF NOT EXISTS items (
    item_id INT AUTO_INCREMENT PRIMARY KEY,
    item_name VARCHAR(50) NOT NULL UNIQUE,
    item_type VARCHAR(30) NOT NULL,
    effect INT NOT NULL DEFAULT 0
);


-- 3. 유저 인벤토리
CREATE TABLE IF NOT EXISTS inventory (
    user_id INT NOT NULL,
    item_id INT NOT NULL,
    quantity INT UNSIGNED NOT NULL DEFAULT 0,

    PRIMARY KEY (user_id, item_id),

    FOREIGN KEY (user_id) REFERENCES users(user_id),
    FOREIGN KEY (item_id) REFERENCES items(item_id)
);


-- 4. 게임 결과
CREATE TABLE IF NOT EXISTS game_results (
    game_id CHAR(36) NOT NULL,
    user_id INT NOT NULL,
    final_score INT NOT NULL DEFAULT 0,
    result ENUM('WIN', 'LOSE') NOT NULL,
    played_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,

    PRIMARY KEY (game_id, user_id),

    FOREIGN KEY (user_id) REFERENCES users(user_id)
);


-- 5. 보상 기록
CREATE TABLE IF NOT EXISTS rewards (
    reward_id INT AUTO_INCREMENT PRIMARY KEY,
    user_id INT NOT NULL,
    reward_description VARCHAR(100) NOT NULL,
    rewarded_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,

    FOREIGN KEY (user_id) REFERENCES users(user_id)
);


-- 테이블 생성 확인
SHOW TABLES;