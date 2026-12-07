-- Ejerce: tabla de 16 coeficientes de 4 bits con valores iniciales, escritura sincrona y lectura asincrona por la misma direccion (RAM distribuida de un puerto).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity arm_coef_table is
  port (
    clk  : in  std_logic;
    we   : in  std_logic;
    addr : in  unsigned(3 downto 0);
    din  : in  std_logic_vector(3 downto 0);
    q    : out std_logic_vector(3 downto 0)
  );
end entity arm_coef_table;

architecture rtl of arm_coef_table is
  type table_t is array (0 to 15) of std_logic_vector(3 downto 0);
  signal mem : table_t := (
    x"1", x"2", x"4", x"7", x"9", x"B", x"C", x"F",
    x"F", x"C", x"B", x"9", x"7", x"4", x"2", x"1");
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if we = '1' then
        mem(to_integer(addr)) <= din;
      end if;
    end if;
  end process;

  q <= mem(to_integer(addr));
end architecture rtl;
