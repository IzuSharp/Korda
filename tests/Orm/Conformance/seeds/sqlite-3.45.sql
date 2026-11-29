PRAGMA foreign_keys = ON;
-- Run once per fresh, disposable fixture database.
CREATE TABLE departments (id INTEGER PRIMARY KEY, name TEXT NOT NULL);
CREATE TABLE users (id INTEGER PRIMARY KEY, name TEXT NOT NULL, age INTEGER, active INTEGER NOT NULL, dept_id INTEGER, FOREIGN KEY (dept_id) REFERENCES departments(id));
CREATE TABLE author (id INTEGER PRIMARY KEY, name TEXT NOT NULL, age INTEGER);
CREATE TABLE book (id INTEGER PRIMARY KEY, author_id INTEGER, title TEXT, price INTEGER, FOREIGN KEY (author_id) REFERENCES author(id));
CREATE TABLE merge_target (id INTEGER PRIMARY KEY, price INTEGER NOT NULL);
INSERT INTO departments (id,name) VALUES (1,'Engineering'),(2,'Operations');
INSERT INTO users (id,name,age,active,dept_id) VALUES
  (1,'Alice',32,1,1),(2,'Bob',18,1,1),(3,'Carol',NULL,0,2),(4,'Dana',44,1,2),(5,'Eve',18,1,NULL);
INSERT INTO author (id,name,age) VALUES (1,'Ada',40),(2,'Bob',20),(3,'Cy',NULL);
INSERT INTO book (id,author_id,title,price) VALUES (11,1,'A',10),(12,1,'B',20),(13,2,'C',5);
INSERT INTO merge_target (id,price) VALUES (11,10),(12,20);
