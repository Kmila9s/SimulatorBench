-- Ejerce: comparador de magnitud de 24 bits con modo con signo / sin signo y salidas lt, eq, gt (restas implicitas con cadena de acarreo).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity ca_compare24 is
  port (
    a         : in  std_logic_vector(23 downto 0);
    b         : in  std_logic_vector(23 downto 0);
    is_signed : in  std_logic;
    lt        : out std_logic;
    eq        : out std_logic;
    gt        : out std_logic
  );
end entity ca_compare24;

architecture rtl of ca_compare24 is
  signal lt_u, lt_s, gt_u, gt_s : boolean;
begin
  lt_u <= unsigned(a) < unsigned(b);
  gt_u <= unsigned(a) > unsigned(b);
  lt_s <= signed(a) < signed(b);
  gt_s <= signed(a) > signed(b);

  lt <= '1' when (is_signed = '1' and lt_s) or (is_signed = '0' and lt_u) else '0';
  gt <= '1' when (is_signed = '1' and gt_s) or (is_signed = '0' and gt_u) else '0';
  eq <= '1' when a = b else '0';
end architecture rtl;
