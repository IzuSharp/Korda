-- Run once per fresh, disposable fixture database.
CREATE TABLE departments (id BIGINT PRIMARY KEY, name TEXT NOT NULL);
CREATE TABLE users (id BIGINT PRIMARY KEY, name TEXT NOT NULL, age INTEGER, active INTEGER NOT NULL, dept_id BIGINT, FOREIGN KEY (dept_id) REFERENCES departments(id));
CREATE TABLE author (id BIGINT PRIMARY KEY, name TEXT NOT NULL, age INTEGER);
CREATE TABLE book (id BIGINT PRIMARY KEY, author_id BIGINT, title TEXT, price INTEGER, FOREIGN KEY (author_id) REFERENCES author(id));
CREATE TABLE merge_target (id BIGINT PRIMARY KEY, price INTEGER NOT NULL);
INSERT INTO departments (id,name) VALUES (1,'Engineering'),(2,'Operations');
INSERT INTO users (id,name,age,active,dept_id) VALUES
  (1,'Alice',32,1,1),(2,'Bob',18,1,1),(3,'Carol',NULL,0,2),(4,'Dana',44,1,2),(5,'Eve',18,1,NULL);
INSERT INTO author (id,name,age) VALUES (1,'Ada',40),(2,'Bob',20),(3,'Cy',NULL);
INSERT INTO book (id,author_id,title,price) VALUES (11,1,'A',10),(12,1,'B',20),(13,2,'C',5);
INSERT INTO merge_target (id,price) VALUES (11,10),(12,20);
CREATE SEQUENCE oracle_seq START WITH 5 INCREMENT BY 1;
