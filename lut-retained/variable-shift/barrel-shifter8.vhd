-- Ejerce: barrel shifter de 8 bits con cantidad variable de 3 bits y cuatro operaciones (shift_left, shift_right, rotate_left, rotate_right con to_integer).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity vs_barrel8 is
  port (
    din    : in  std_logic_vector(7 downto 0);
    amount : in  std_logic_vector(2 downto 0);
    op     : in  std_logic_vector(1 downto 0);
    dout   : out std_logic_vector(7 downto 0)
  );
end entity vs_barrel8;

architecture rtl of vs_barrel8 is
  signal x : unsigned(7 downto 0);
  signal n : natural range 0 to 7;
begin
  x <= unsigned(din);
  n <= to_integer(unsigned(amount));

  with op select dout <=
    std_logic_vector(shift_left(x, n))   when "00",
    std_logic_vector(shift_right(x, n))  when "01",
    std_logic_vector(rotate_left(x, n))  when "10",
    std_logic_vector(rotate_right(x, n)) when others;
end architecture rtl;
