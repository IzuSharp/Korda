CREATE TABLE korda_driver_parent (
  a INT NOT NULL,
  b SMALLINT NOT NULL,
  PRIMARY KEY (a,b)
);
CREATE TABLE korda_driver_values (
  id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
  a INT NOT NULL,
  b SMALLINT NOT NULL,
  unsigned_value BIGINT UNSIGNED NOT NULL,
  amount DECIMAL(5,2) DEFAULT NULL,
  text_value VARCHAR(64) NOT NULL,
  binary_value VARBINARY(64),
  json_value JSON CHECK (JSON_VALID(json_value)),
  local_time DATETIME(6),
  doubled INT GENERATED ALWAYS AS (a*2) STORED,
  hidden_sum INT GENERATED ALWAYS AS (a+b) VIRTUAL INVISIBLE,
  mood ENUM('sad','ok','happy'),
  choices SET('sad','ok','happy'),
  plain_text LONGTEXT,
  CONSTRAINT fk_korda_driver FOREIGN KEY(a,b) REFERENCES korda_driver_parent(a,b)
)
